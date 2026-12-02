using Application.Abstractions.Persistence;
using Application.DTOs;
using MediatR;
using Shared.Security.Time;

namespace Application.Features.Reports.BestSellers;

public class GetBestSellersHandler(IOrderReportReader reader, StoreCalendar calendar)
    : IRequestHandler<GetBestSellersQuery, BestSellersDto>
{
    public const int DefaultLimit = 10;
    public const int MaxLimit = 50;

    public async Task<BestSellersDto> Handle(GetBestSellersQuery request, CancellationToken ct)
    {
        var period = ReportPeriod.Create(request.From, request.To, calendar);
        var sortBy = request.SortBy ?? BestSellerSort.Units;
        var limit = Math.Clamp(request.Limit ?? DefaultLimit, 1, MaxLimit);

        var rows = await reader.GetBestSellersAsync(
            period.Utc.StartUtc.UtcDateTime, period.Utc.EndUtc.UtcDateTime, sortBy, limit, ct);

        return new BestSellersDto(
            period.From,
            period.To,
            sortBy.ToString().ToLowerInvariant(),
            rows.Select(r => new BestSellerDto(r.ProductId, r.ProductName, r.Units, r.Revenue)).ToList());
    }
}
