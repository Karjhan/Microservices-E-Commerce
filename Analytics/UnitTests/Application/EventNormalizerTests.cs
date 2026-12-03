using Application.Features.Ingest;
using Contracts.Events;
using FluentAssertions;

namespace UnitTests.Application;

public class EventNormalizerTests
{
    private static readonly DateTime Now = new(2026, 11, 24, 15, 0, 0, DateTimeKind.Utc);
    private const string Key = "k_7f3c0a1b2c3d4e5f";
    private const string ProductId = "3f2a0000-0000-0000-0000-000000000000";

    private static EventDto PageView(string? path, DateTimeOffset? at = null, string? key = Key) =>
        new("page_view", at ?? Now, key, path, null, null);

    private static EventDto Search(string? query, int? results = 3, string type = "search") =>
        new(type, Now, Key, null, query, results);

    [Fact]
    public void Page_view_keeps_the_path()
    {
        var e = EventNormalizer.Normalize(PageView("/products"), Now)!;

        e.Kind.Should().Be(EventKind.PageView);
        e.Path.Should().Be("/products");
        e.ProductId.Should().BeNull();
        e.OccurredAt.Should().Be(Now);
        e.SessionKey.Should().Be(Key);
    }

    [Theory]
    [InlineData("/products?color=red&page=2", "/products")]
    [InlineData("/products#reviews", "/products")]
    [InlineData("/search?q=pla%20tough#top", "/search")]
    [InlineData("/?utm_source=mail", "/")]
    public void Query_string_and_fragment_are_removed_from_paths(string raw, string expected)
    {
        EventNormalizer.Normalize(PageView(raw), Now)!.Path.Should().Be(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("products")]
    [InlineData("https://example.com/products")]
    [InlineData("/with space")]
    [InlineData("/tab\there")]
    [InlineData("/new\nline")]
    public void Malformed_paths_are_dropped(string? path)
    {
        EventNormalizer.Normalize(PageView(path), Now).Should().BeNull();
    }

    [Fact]
    public void Path_length_is_limited_after_the_query_is_removed()
    {
        var atLimit = "/" + new string('a', 299);
        var overLimit = "/" + new string('a', 300);

        EventNormalizer.Normalize(PageView(atLimit), Now).Should().NotBeNull();
        EventNormalizer.Normalize(PageView(overLimit), Now).Should().BeNull();
        EventNormalizer.Normalize(PageView(atLimit + "?" + new string('b', 500)), Now)!.Path.Should().Be(atLimit);
    }

    [Theory]
    [InlineData("/products/3f2a0000-0000-0000-0000-000000000000")]
    [InlineData("/products/3f2a0000-0000-0000-0000-000000000000/")]
    [InlineData("/products/3f2a0000-0000-0000-0000-000000000000?ref=home")]
    public void Product_pages_carry_the_product_id(string path)
    {
        EventNormalizer.Normalize(PageView(path), Now)!.ProductId.Should().Be(Guid.Parse(ProductId));
    }

    [Theory]
    [InlineData("/products")]
    [InlineData("/products/not-a-guid")]
    [InlineData("/products/3f2a0000-0000-0000-0000-000000000000/reviews")]
    [InlineData("/admin/products/3f2a0000-0000-0000-0000-000000000000")]
    [InlineData("/orders/3f2a0000-0000-0000-0000-000000000000")]
    public void Other_pages_have_no_product_id(string path)
    {
        EventNormalizer.Normalize(PageView(path), Now)!.ProductId.Should().BeNull();
    }

    [Fact]
    public void Events_older_than_a_day_are_dropped()
    {
        EventNormalizer.Normalize(PageView("/", Now.AddHours(-24).AddSeconds(1)), Now).Should().NotBeNull();
        EventNormalizer.Normalize(PageView("/", Now.AddHours(-24).AddSeconds(-1)), Now).Should().BeNull();
    }

    [Fact]
    public void Events_more_than_five_minutes_in_the_future_are_dropped()
    {
        EventNormalizer.Normalize(PageView("/", Now.AddMinutes(5).AddSeconds(-1)), Now).Should().NotBeNull();
        EventNormalizer.Normalize(PageView("/", Now.AddMinutes(5).AddSeconds(1)), Now).Should().BeNull();
    }

    [Fact]
    public void Offsets_are_converted_to_utc()
    {
        var at = new DateTimeOffset(2026, 11, 24, 17, 0, 0, TimeSpan.FromHours(2));

        EventNormalizer.Normalize(PageView("/", at), Now)!.OccurredAt.Should().Be(Now);
    }

    [Fact]
    public void Missing_time_is_dropped()
    {
        EventNormalizer.Normalize(new EventDto("page_view", null, Key, "/", null, null), Now).Should().BeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("short")]
    [InlineData("k_has spaces_in_the_key")]
    [InlineData("k_has/slashes_in_the_key")]
    public void Invalid_session_keys_are_dropped(string? key)
    {
        EventNormalizer.Normalize(PageView("/", key: key), Now).Should().BeNull();
    }

    [Fact]
    public void Session_key_length_is_between_sixteen_and_sixty_four()
    {
        EventNormalizer.Normalize(PageView("/", key: new string('a', 15)), Now).Should().BeNull();
        EventNormalizer.Normalize(PageView("/", key: new string('a', 16)), Now).Should().NotBeNull();
        EventNormalizer.Normalize(PageView("/", key: new string('a', 64)), Now).Should().NotBeNull();
        EventNormalizer.Normalize(PageView("/", key: new string('a', 65)), Now).Should().BeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData("login")]
    [InlineData("PAGE_VIEW")]
    [InlineData(null)]
    public void Unknown_event_types_are_dropped(string? type)
    {
        EventNormalizer.Normalize(new EventDto(type, Now, Key, "/", null, null), Now).Should().BeNull();
    }

    [Fact]
    public void Search_query_is_lower_cased_trimmed_and_whitespace_collapsed()
    {
        var e = EventNormalizer.Normalize(Search("   PLA   Tough\tFilament \n"), Now)!;

        e.Kind.Should().Be(EventKind.Search);
        e.Query.Should().Be("pla tough filament");
        e.ResultCount.Should().Be(3);
        e.Path.Should().BeNull();
    }

    [Fact]
    public void Assistant_events_keep_the_question_and_source_count()
    {
        var e = EventNormalizer.Normalize(Search("Is PETG food safe?", 2, "assistant"), Now)!;

        e.Kind.Should().Be(EventKind.Assistant);
        e.Query.Should().Be("is petg food safe?");
        e.ResultCount.Should().Be(2);
    }

    [Fact]
    public void Search_with_no_results_is_kept()
    {
        EventNormalizer.Normalize(Search("unobtainium", 0), Now)!.ResultCount.Should().Be(0);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("    ")]
    public void Empty_queries_are_dropped(string? query)
    {
        EventNormalizer.Normalize(Search(query), Now).Should().BeNull();
    }

    [Fact]
    public void Query_length_is_limited()
    {
        EventNormalizer.Normalize(Search(new string('a', 200)), Now).Should().NotBeNull();
        EventNormalizer.Normalize(Search(new string('a', 201)), Now).Should().BeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData(-1)]
    public void Search_needs_a_valid_result_count(int? results)
    {
        EventNormalizer.Normalize(Search("pla", results), Now).Should().BeNull();
    }
}