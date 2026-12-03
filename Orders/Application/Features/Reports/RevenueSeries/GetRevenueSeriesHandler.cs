using Application.Abstractions.Persistence;
using Application.DTOs;
using MediatR;
using Shared.Security.Time;

namespace Application.Features.Reports.RevenueSeries;

public class GetRevenueSeriesHandler(IOrderReportReader reader, StoreCalendar calendar)
    : IRequestHandler<GetRevenueSeriesQuery, RevenueSeriesDto>
{
    public async Task<RevenueSeriesDto> Handle(GetRevenueSeriesQuery request, CancellationToken ct)
    {
        var period = ReportPeriod.Create(request.From, request.To, calendar);

        var rows = await reader.GetRevenueRowsAsync(
            period.Utc.StartUtc.UtcDateTime, period.Utc.EndUtc.UtcDateTime, ct);

        var perDay = rows
            .GroupBy(r => calendar.LocalDate(new DateTimeOffset(DateTime.SpecifyKind(r.CreatedAt, DateTimeKind.Utc))))
            .ToDictionary(g => g.Key, g => (Revenue: g.Sum(r => r.TotalAmount), Count: g.Count()));

        var points = new List<RevenuePointDto>(period.Days);
        for (var day = period.From; day <= period.To; day = day.AddDays(1))
        {
            perDay.TryGetValue(day, out var value);
            points.Add(new RevenuePointDto(day, value.Revenue, value.Count));
        }

        return new RevenueSeriesDto(period.From, period.To, "day", points);
    }
}
