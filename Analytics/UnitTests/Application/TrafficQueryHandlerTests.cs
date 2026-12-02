using Application.Abstractions.Persistence;
using Application.Features.Traffic.PageViewsSeries;
using Application.Features.Traffic.Summary;
using Application.Features.Traffic.TopProducts;
using Application.Features.Traffic.TopSearches;
using Domain.Enums;
using FluentAssertions;
using Moq;
using Shared.Security.Time;

namespace UnitTests.Application;

public class TrafficQueryHandlerTests
{
    private readonly Mock<ITrafficRepository> _repository = new();
    private readonly StoreCalendar _calendar = new("Europe/Bucharest");

    [Fact]
    public async Task Series_buckets_by_store_local_day_and_fills_empty_days()
    {
        var julyFirstEveningUtc = new DateTime(2026, 7, 1, 20, 59, 0, DateTimeKind.Utc);
        var julySecondLocal = new DateTime(2026, 7, 1, 21, 0, 0, DateTimeKind.Utc);
        _repository.Setup(r => r.GetVisitStartsAsync(It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([julyFirstEveningUtc, julySecondLocal]);
        _repository.Setup(r => r.GetPageViewTimesAsync(It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([julyFirstEveningUtc, julyFirstEveningUtc, julySecondLocal]);

        var handler = new GetPageViewsSeriesHandler(_repository.Object, _calendar);

        var result = await handler.Handle(
            new GetPageViewsSeriesQuery(new DateOnly(2026, 7, 1), new DateOnly(2026, 7, 3)), CancellationToken.None);

        result.Bucket.Should().Be("day");
        result.Points.Select(p => p.Date).Should().Equal(new DateOnly(2026, 7, 1), new DateOnly(2026, 7, 2), new DateOnly(2026, 7, 3));
        result.Points.Select(p => p.Visits).Should().Equal(1, 1, 0);
        result.Points.Select(p => p.PageViews).Should().Equal(2, 1, 0);
    }

    [Fact]
    public async Task Series_queries_the_utc_range_of_the_store_days()
    {
        _repository.Setup(r => r.GetVisitStartsAsync(It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        _repository.Setup(r => r.GetPageViewTimesAsync(It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var handler = new GetPageViewsSeriesHandler(_repository.Object, _calendar);

        await handler.Handle(new GetPageViewsSeriesQuery(new DateOnly(2026, 7, 1), new DateOnly(2026, 7, 1)), CancellationToken.None);

        var from = new DateTime(2026, 6, 30, 21, 0, 0, DateTimeKind.Utc);
        var to = new DateTime(2026, 7, 1, 21, 0, 0, DateTimeKind.Utc);
        _repository.Verify(r => r.GetVisitStartsAsync(from, to, It.IsAny<CancellationToken>()), Times.Once);
        _repository.Verify(r => r.GetPageViewTimesAsync(from, to, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Summary_includes_the_previous_period_only_when_asked()
    {
        _repository.Setup(r => r.GetTotalsAsync(It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TrafficTotals(3, 2, 9));
        var handler = new GetTrafficSummaryHandler(_repository.Object, _calendar);
        var from = new DateOnly(2026, 11, 10);
        var to = new DateOnly(2026, 11, 16);

        var without = await handler.Handle(new GetTrafficSummaryQuery(from, to, false), CancellationToken.None);
        var with = await handler.Handle(new GetTrafficSummaryQuery(from, to, true), CancellationToken.None);

        without.Previous.Should().BeNull();
        with.Previous.Should().NotBeNull();
        with.Visits.Should().Be(3);
        with.UniqueVisitors.Should().Be(2);
        with.PageViews.Should().Be(9);
        _repository.Verify(r => r.GetTotalsAsync(
            _calendar.StartOfDayUtc(new DateOnly(2026, 11, 3)).UtcDateTime,
            _calendar.StartOfDayUtc(new DateOnly(2026, 11, 10)).UtcDateTime,
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData(null, 10)]
    [InlineData(0, 1)]
    [InlineData(-5, 1)]
    [InlineData(7, 7)]
    [InlineData(500, 50)]
    public async Task Top_products_clamps_the_limit(int? requested, int expected)
    {
        _repository.Setup(r => r.GetTopProductsAsync(It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        var handler = new GetTopProductsHandler(_repository.Object, _calendar);

        await handler.Handle(new GetTopProductsQuery(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 2), requested), CancellationToken.None);

        _repository.Verify(r => r.GetTopProductsAsync(It.IsAny<DateTime>(), It.IsAny<DateTime>(), expected, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData(null, 10)]
    [InlineData(1000, 50)]
    public async Task Top_searches_clamps_the_limit_for_both_lists(int? requested, int expected)
    {
        _repository.Setup(r => r.GetTopSearchesAsync(It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new SearchRow(SearchSource.Assistant, "pla", 4)]);
        var handler = new GetTopSearchesHandler(_repository.Object, _calendar);

        var result = await handler.Handle(
            new GetTopSearchesQuery(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 2), requested), CancellationToken.None);

        _repository.Verify(r => r.GetTopSearchesAsync(It.IsAny<DateTime>(), It.IsAny<DateTime>(), expected, false, It.IsAny<CancellationToken>()), Times.Once);
        _repository.Verify(r => r.GetTopSearchesAsync(It.IsAny<DateTime>(), It.IsAny<DateTime>(), expected, true, It.IsAny<CancellationToken>()), Times.Once);
        result.Items.Single().Source.Should().Be("assistant");
        result.ZeroResultQueries.Single().Query.Should().Be("pla");
    }

    [Fact]
    public async Task Reports_refuse_a_period_longer_than_the_maximum()
    {
        var handler = new GetTopProductsHandler(_repository.Object, _calendar);

        var act = () => handler.Handle(
            new GetTopProductsQuery(new DateOnly(2025, 1, 1), new DateOnly(2026, 11, 1), null), CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
    }
}