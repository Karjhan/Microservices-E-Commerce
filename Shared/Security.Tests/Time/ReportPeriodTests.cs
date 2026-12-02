using FluentAssertions;
using Shared.Security.Time;

namespace Shared.Security.Tests.Time;

public class ReportPeriodTests
{
    private readonly StoreCalendar _calendar = new("Europe/Bucharest");

    [Fact]
    public void Creates_the_utc_range_for_whole_store_days()
    {
        var period = ReportPeriod.Create(new DateOnly(2026, 1, 15), new DateOnly(2026, 1, 16), _calendar);

        period.Days.Should().Be(2);
        period.Utc.StartUtc.Should().Be(new DateTimeOffset(2026, 1, 14, 22, 0, 0, TimeSpan.Zero));
        period.Utc.EndUtc.Should().Be(new DateTimeOffset(2026, 1, 16, 22, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public void Missing_bounds_are_rejected_naming_the_parameter()
    {
        var noFrom = () => ReportPeriod.Create((DateOnly?)null, new DateOnly(2026, 1, 1), _calendar);
        var noTo = () => ReportPeriod.Create(new DateOnly(2026, 1, 1), (DateOnly?)null, _calendar);

        noFrom.Should().Throw<ArgumentException>().WithMessage("*'from' is required*");
        noTo.Should().Throw<ArgumentException>().WithMessage("*'to' is required*");
    }

    [Fact]
    public void To_before_from_is_rejected()
    {
        var act = () => ReportPeriod.Create(new DateOnly(2026, 1, 2), new DateOnly(2026, 1, 1), _calendar);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void A_period_of_exactly_the_maximum_length_is_accepted_and_one_day_more_is_not()
    {
        var from = new DateOnly(2026, 1, 1);

        var ok = () => ReportPeriod.Create(from, from.AddDays(ReportPeriod.MaxDays - 1), _calendar);
        var tooLong = () => ReportPeriod.Create(from, from.AddDays(ReportPeriod.MaxDays), _calendar);

        ok.Should().NotThrow();
        tooLong.Should().Throw<ArgumentException>().WithMessage($"*{ReportPeriod.MaxDays} days*");
    }

    [Fact]
    public void Previous_period_is_equally_long_and_adjacent()
    {
        var period = ReportPeriod.Create(new DateOnly(2026, 6, 8), new DateOnly(2026, 6, 14), _calendar);

        var previous = period.Previous(_calendar);

        previous.From.Should().Be(new DateOnly(2026, 6, 1));
        previous.To.Should().Be(new DateOnly(2026, 6, 7));
        previous.Days.Should().Be(period.Days);
        previous.Utc.EndUtc.Should().Be(period.Utc.StartUtc);
    }
}
