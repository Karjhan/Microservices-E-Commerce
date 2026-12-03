using Application.Abstractions.Persistence;
using Application.DTOs;
using MediatR;
using Shared.Security.Time;

namespace Application.Features.Traffic.Summary;

public class GetTrafficSummaryHandler(ITrafficRepository repository, StoreCalendar calendar)
    : IRequestHandler<GetTrafficSummaryQuery, TrafficSummaryDto>
{
    public async Task<TrafficSummaryDto> Handle(GetTrafficSummaryQuery request, CancellationToken ct)
    {
        var period = ReportPeriod.Create(request.From, request.To, calendar);

        var current = await ComputeAsync(period, ct);

        TrafficFiguresDto? previous = null;
        if (request.ComparePrevious)
        {
            previous = await ComputeAsync(period.Previous(calendar), ct);
        }

        return new TrafficSummaryDto(
            period.From,
            period.To,
            current.Visits,
            current.UniqueVisitors,
            current.PageViews,
            previous);
    }

    private async Task<TrafficFiguresDto> ComputeAsync(ReportPeriod period, CancellationToken ct)
    {
        var totals = await repository.GetTotalsAsync(
            period.Utc.StartUtc.UtcDateTime, period.Utc.EndUtc.UtcDateTime, ct);

        return new TrafficFiguresDto(totals.Visits, totals.UniqueVisitors, totals.PageViews);
    }
}