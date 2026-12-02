using Application.Abstractions.Persistence;
using Application.DTOs;
using Domain.Enums;
using MediatR;
using Shared.Security.Time;

namespace Application.Features.Reports.Summary;

public class GetSalesSummaryHandler(IOrderReportReader reader, StoreCalendar calendar)
    : IRequestHandler<GetSalesSummaryQuery, SalesSummaryDto>
{
    public const string DefaultCurrency = "EUR";

    public async Task<SalesSummaryDto> Handle(GetSalesSummaryQuery request, CancellationToken ct)
    {
        var period = ReportPeriod.Create(request.From, request.To, calendar);

        var (current, currency) = await ComputeAsync(period, ct);

        SalesFiguresDto? previous = null;
        if (request.ComparePrevious)
        {
            (previous, _) = await ComputeAsync(period.Previous(calendar), ct);
        }

        return new SalesSummaryDto(
            current.From,
            current.To,
            currency,
            current.GrossRevenue,
            current.OrderCount,
            current.AverageOrderValue,
            current.OrdersByStatus,
            previous);
    }

    private async Task<(SalesFiguresDto Figures, string Currency)> ComputeAsync(ReportPeriod period, CancellationToken ct)
    {
        var totals = await reader.GetStatusTotalsAsync(
            period.Utc.StartUtc.UtcDateTime, period.Utc.EndUtc.UtcDateTime, ct);

        var ordersByStatus = Enum.GetValues<OrderStatus>()
            .Select(status => new StatusCountDto(status.ToString(), totals.Where(t => t.Status == status).Sum(t => t.Count)))
            .ToList();

        var counted = totals.Where(t => RevenueRules.Counts(t.Status)).ToList();
        var revenue = counted.Sum(t => t.Amount);
        var orderCount = counted.Sum(t => t.Count);
        var average = orderCount == 0 ? 0m : Math.Round(revenue / orderCount, 2, MidpointRounding.AwayFromZero);

        var currency = counted
            .GroupBy(t => t.Currency)
            .OrderByDescending(g => g.Sum(t => t.Count))
            .Select(g => g.Key)
            .FirstOrDefault() ?? DefaultCurrency;

        return (new SalesFiguresDto(period.From, period.To, revenue, orderCount, average, ordersByStatus), currency);
    }
}
