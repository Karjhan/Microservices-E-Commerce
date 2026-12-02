using Application.Abstractions.Persistence;
using Application.DTOs;
using MediatR;
using Shared.Security.Time;

namespace Application.Features.Traffic.PageViewsSeries;

public class GetPageViewsSeriesHandler(ITrafficRepository repository, StoreCalendar calendar)
    : IRequestHandler<GetPageViewsSeriesQuery, PageViewsSeriesDto>
{
    public async Task<PageViewsSeriesDto> Handle(GetPageViewsSeriesQuery request, CancellationToken ct)
    {
        var period = ReportPeriod.Create(request.From, request.To, calendar);
        var fromUtc = period.Utc.StartUtc.UtcDateTime;
        var toUtc = period.Utc.EndUtc.UtcDateTime;

        var visitStarts = await repository.GetVisitStartsAsync(fromUtc, toUtc, ct);
        var pageViewTimes = await repository.GetPageViewTimesAsync(fromUtc, toUtc, ct);

        var visitsPerDay = CountPerDay(visitStarts);
        var pageViewsPerDay = CountPerDay(pageViewTimes);

        var points = new List<TrafficPointDto>(period.Days);
        for (var day = period.From; day <= period.To; day = day.AddDays(1))
        {
            visitsPerDay.TryGetValue(day, out var visits);
            pageViewsPerDay.TryGetValue(day, out var pageViews);
            points.Add(new TrafficPointDto(day, visits, pageViews));
        }

        return new PageViewsSeriesDto(period.From, period.To, "day", points);
    }

    private Dictionary<DateOnly, int> CountPerDay(IReadOnlyList<DateTime> instants) =>
        instants
            .GroupBy(t => calendar.LocalDate(new DateTimeOffset(DateTime.SpecifyKind(t, DateTimeKind.Utc))))
            .ToDictionary(g => g.Key, g => g.Count());
}