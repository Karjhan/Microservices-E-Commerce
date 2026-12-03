using Application.Features.Ingest;
using Contracts.Events;
using Domain.Enums;
using FluentAssertions;
using Infrastructure.Bots;
using Infrastructure.Privacy;
using Moq;
using Shared.Security.Authorization;
using Shared.Security.Time;
using UnitTests.Helpers;

namespace UnitTests.Application;

public class IngestEventsHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 24, 15, 0, 0, TimeSpan.Zero);
    private const string BrowserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) Chrome/120.0.0.0 Safari/537.36";
    private const string KeyOne = "k_session_one_0001";
    private const string KeyTwo = "k_session_two_0002";
    private const string ProductA = "3f2a0000-0000-0000-0000-00000000000a";

    private readonly FakeTrafficRepository _repository = new();
    private readonly FakeSaltProvider _salts = new();
    private readonly Mock<ICurrentUser> _user = new();
    private DateTimeOffset _clock = Now;

    private IngestEventsHandler CreateHandler() => new(
        new BotDetector(),
        new AdminRequestFilter(_user.Object),
        _salts,
        new VisitorHasher(),
        _repository,
        new StoreCalendar("Europe/Bucharest"),
        new FixedTimeProvider(_clock));

    private static EventDto View(string path, DateTimeOffset at, string key = KeyOne) =>
        new("page_view", at, key, path, null, null);

    private Task Send(IngestEventsHandler handler, string? agent, params EventDto[] events) =>
        handler.Handle(new IngestEventsCommand(events, "203.0.113.10", agent), CancellationToken.None);

    [Fact]
    public async Task Repeat_views_in_one_session_make_one_visit_with_every_page_view()
    {
        var handler = CreateHandler();

        await Send(handler, BrowserAgent,
            View($"/products/{ProductA}", Now.AddSeconds(-50)),
            View($"/products/{ProductA}", Now.AddSeconds(-30)),
            View("/products", Now.AddSeconds(-10)));

        _repository.Visits.Should().ContainSingle();
        var visit = _repository.Visits[0];
        visit.PageViewCount.Should().Be(3);
        visit.PageViews.Should().HaveCount(3);
        visit.PageViews.Count(p => p.ProductId == Guid.Parse(ProductA)).Should().Be(2);
        _repository.SaveCalls.Should().Be(1);
    }

    [Fact]
    public async Task A_later_request_in_the_same_session_continues_the_visit()
    {
        var handler = CreateHandler();

        await Send(handler, BrowserAgent, View("/products", Now.AddMinutes(-10)));
        await Send(handler, BrowserAgent, View("/search", Now.AddMinutes(-5)));

        _repository.Visits.Should().ContainSingle();
        _repository.Visits[0].PageViewCount.Should().Be(2);
    }

    [Fact]
    public async Task Thirty_minutes_without_activity_starts_a_new_visit()
    {
        var handler = CreateHandler();

        await Send(handler, BrowserAgent,
            View("/products", Now.AddMinutes(-90)),
            View("/products", Now.AddMinutes(-70)),
            View("/products", Now.AddMinutes(-10)));

        _repository.Visits.Should().HaveCount(2);
        _repository.Visits.Select(v => v.PageViewCount).Should().Equal(2, 1);
    }

    [Fact]
    public async Task Events_in_a_batch_are_ordered_by_time_before_grouping()
    {
        var handler = CreateHandler();

        await Send(handler, BrowserAgent,
            View("/c", Now.AddMinutes(-1)),
            View("/a", Now.AddMinutes(-3)),
            View("/b", Now.AddMinutes(-2)));

        _repository.Visits.Should().ContainSingle();
        _repository.Visits[0].StartedAt.Should().Be(Now.AddMinutes(-3).UtcDateTime);
        _repository.Visits[0].LastSeenAt.Should().Be(Now.AddMinutes(-1).UtcDateTime);
    }

    [Fact]
    public async Task Different_session_keys_are_different_visits()
    {
        var handler = CreateHandler();

        await Send(handler, BrowserAgent,
            View("/products", Now.AddMinutes(-2), KeyOne),
            View("/products", Now.AddMinutes(-1), KeyTwo));

        _repository.Visits.Should().HaveCount(2);
    }

    [Fact]
    public async Task The_same_session_key_from_another_visitor_is_a_different_visit()
    {
        var handler = CreateHandler();

        await handler.Handle(new IngestEventsCommand([View("/a", Now.AddMinutes(-2))], "203.0.113.10", BrowserAgent), CancellationToken.None);
        await handler.Handle(new IngestEventsCommand([View("/a", Now.AddMinutes(-1))], "203.0.113.99", BrowserAgent), CancellationToken.None);

        _repository.Visits.Should().HaveCount(2);
        _repository.Visits[0].VisitorHash.Should().NotEqual(_repository.Visits[1].VisitorHash);
    }

    [Fact]
    public async Task Visitor_hash_uses_the_salt_of_the_store_local_day()
    {
        _clock = new DateTimeOffset(2026, 7, 1, 22, 30, 0, TimeSpan.Zero);
        var handler = CreateHandler();

        await Send(handler, BrowserAgent, View("/", _clock.AddMinutes(-1)));

        _salts.RequestedDays.Should().Equal(new DateOnly(2026, 7, 2));
    }

    [Fact]
    public async Task Visit_stores_a_hash_not_the_address_or_user_agent()
    {
        var handler = CreateHandler();

        await Send(handler, BrowserAgent, View("/", Now.AddMinutes(-1)));

        var visit = _repository.Visits.Single();
        visit.VisitorHash.Should().HaveCount(32);
        visit.VisitorHash.Should().Equal(new VisitorHasher().Hash(_salts.Salt, "203.0.113.10", BrowserAgent));
    }

    [Fact]
    public async Task Administrator_requests_are_dropped()
    {
        _user.Setup(u => u.IsAdmin).Returns(true);
        var handler = CreateHandler();

        await Send(handler, BrowserAgent, View("/products", Now.AddMinutes(-1)));

        _repository.Visits.Should().BeEmpty();
        _repository.Searches.Should().BeEmpty();
        _repository.SaveCalls.Should().Be(0);
    }

    [Theory]
    [InlineData("Mozilla/5.0 (compatible; Googlebot/2.1; +http://www.google.com/bot.html)")]
    [InlineData("curl/8.5.0")]
    [InlineData("")]
    [InlineData(null)]
    public async Task Bot_and_missing_user_agent_requests_are_dropped(string? agent)
    {
        var handler = CreateHandler();

        await Send(handler, agent, View("/products", Now.AddMinutes(-1)));

        _repository.Visits.Should().BeEmpty();
        _repository.SaveCalls.Should().Be(0);
    }

    [Fact]
    public async Task Only_malformed_events_are_dropped_from_a_batch()
    {
        var handler = CreateHandler();

        await Send(handler, BrowserAgent,
            View("/products", Now.AddMinutes(-1)),
            View("no-slash", Now.AddMinutes(-1)),
            View("/old", Now.AddHours(-25)),
            View("/future", Now.AddHours(1)),
            new EventDto("mystery", Now, KeyOne, "/x", null, null));

        _repository.Visits.Should().ContainSingle();
        _repository.Visits[0].PageViews.Select(p => p.Path).Should().Equal("/products");
    }

    [Fact]
    public async Task A_batch_with_nothing_valid_saves_nothing()
    {
        var handler = CreateHandler();

        await Send(handler, BrowserAgent, View("no-slash", Now));

        _repository.SaveCalls.Should().Be(0);
        _salts.RequestedDays.Should().BeEmpty();
    }

    [Fact]
    public async Task Query_strings_never_reach_storage()
    {
        var handler = CreateHandler();

        await Send(handler, BrowserAgent, View($"/products/{ProductA}?email=a@b.c&token=secret#x", Now.AddMinutes(-1)));

        var view = _repository.Visits.Single().PageViews.Single();
        view.Path.Should().Be($"/products/{ProductA}");
        view.ProductId.Should().Be(Guid.Parse(ProductA));
    }

    [Fact]
    public async Task Search_and_assistant_events_are_stored_as_normalized_queries()
    {
        var handler = CreateHandler();

        await Send(handler, BrowserAgent,
            new EventDto("search", Now.AddMinutes(-2), KeyOne, null, "  PLA  Tough ", 0),
            new EventDto("assistant", Now.AddMinutes(-1), KeyOne, null, "Is PETG food safe?", 3));

        _repository.Visits.Should().BeEmpty();
        _repository.Searches.Should().HaveCount(2);
        _repository.Searches[0].Source.Should().Be(SearchSource.Search);
        _repository.Searches[0].QueryNormalized.Should().Be("pla tough");
        _repository.Searches[0].ResultCount.Should().Be(0);
        _repository.Searches[1].Source.Should().Be(SearchSource.Assistant);
        _repository.Searches[1].QueryNormalized.Should().Be("is petg food safe?");
        _repository.Searches[1].ResultCount.Should().Be(3);
    }
}