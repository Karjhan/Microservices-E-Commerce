using Application.Features.Ingest;
using Domain.Entities;
using FluentAssertions;

namespace UnitTests.Domain;

public class VisitSessionizerTests
{
    private static readonly byte[] Hash = Enumerable.Repeat((byte)7, 32).ToArray();
    private static readonly DateTime Start = new(2026, 11, 24, 10, 0, 0, DateTimeKind.Utc);
    private const string Key = "k_session_key_0001";

    [Fact]
    public void First_event_starts_a_visit()
    {
        var visit = VisitSessionizer.Assign(null, Hash, Key, Start);

        visit.StartedAt.Should().Be(Start);
        visit.LastSeenAt.Should().Be(Start);
        visit.SessionKey.Should().Be(Key);
        visit.VisitorHash.Should().Equal(Hash);
    }

    [Fact]
    public void Event_one_minute_later_continues_the_visit()
    {
        var first = VisitSessionizer.Assign(null, Hash, Key, Start);

        var second = VisitSessionizer.Assign(first, Hash, Key, Start.AddMinutes(1));

        second.Should().BeSameAs(first);
    }

    [Fact]
    public void Event_just_inside_the_thirty_minute_window_continues_the_visit()
    {
        var first = VisitSessionizer.Assign(null, Hash, Key, Start);

        var second = VisitSessionizer.Assign(first, Hash, Key, Start.AddMinutes(30).AddTicks(-1));

        second.Should().BeSameAs(first);
    }

    [Fact]
    public void Event_exactly_thirty_minutes_later_starts_a_new_visit()
    {
        var first = VisitSessionizer.Assign(null, Hash, Key, Start);

        var second = VisitSessionizer.Assign(first, Hash, Key, Start.AddMinutes(30));

        second.Should().NotBeSameAs(first);
        second.StartedAt.Should().Be(Start.AddMinutes(30));
    }

    [Fact]
    public void Window_is_measured_from_the_last_event_not_from_the_start()
    {
        var visit = VisitSessionizer.Assign(null, Hash, Key, Start);
        visit.RecordPageView(Start, "/products", null);

        foreach (var minutes in new[] { 20, 40, 60, 80 })
        {
            var next = VisitSessionizer.Assign(visit, Hash, Key, Start.AddMinutes(minutes));
            next.Should().BeSameAs(visit);
            visit.RecordPageView(Start.AddMinutes(minutes), "/products", null);
        }

        visit.PageViewCount.Should().Be(5);
    }

    [Fact]
    public void Repeat_events_with_the_same_session_key_count_as_one_visit()
    {
        var visits = new List<Visit>();
        Visit? current = null;

        for (var i = 0; i < 5; i++)
        {
            var visit = VisitSessionizer.Assign(current, Hash, Key, Start.AddSeconds(i * 20));
            if (!ReferenceEquals(visit, current))
            {
                visits.Add(visit);
            }

            visit.RecordPageView(Start.AddSeconds(i * 20), "/products/3f2a0000-0000-0000-0000-000000000000", null);
            current = visit;
        }

        visits.Should().HaveCount(1);
        visits[0].PageViewCount.Should().Be(5);
    }

    [Fact]
    public void A_late_arriving_older_event_joins_the_visit()
    {
        var visit = Visit.Start(Hash, Key, Start);
        visit.RecordPageView(Start.AddMinutes(10), "/products", null);

        var assigned = VisitSessionizer.Assign(visit, Hash, Key, Start.AddMinutes(5));

        assigned.Should().BeSameAs(visit);
    }

    [Fact]
    public void Recording_a_page_view_moves_the_visit_boundaries()
    {
        var visit = Visit.Start(Hash, Key, Start);

        visit.RecordPageView(Start.AddMinutes(10), "/a", null);
        visit.RecordPageView(Start.AddMinutes(-2), "/b", null);

        visit.StartedAt.Should().Be(Start.AddMinutes(-2));
        visit.LastSeenAt.Should().Be(Start.AddMinutes(10));
        visit.PageViewCount.Should().Be(2);
    }
}