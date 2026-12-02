using Application.Abstractions.Persistence;
using Application.DTOs;
using MediatR;
using Shared.Security.Time;

namespace Application.Features.Traffic.TopProducts;

public class GetTopProductsHandler(ITrafficRepository repository, StoreCalendar calendar)
    : IRequestHandler<GetTopProductsQuery, TopProductsDto>
{
    public const int DefaultLimit = 10;
    public const int MaxLimit = 50;

    public async Task<TopProductsDto> Handle(GetTopProductsQuery request, CancellationToken ct)
    {
        var period = ReportPeriod.Create(request.From, request.To, calendar);
        var limit = Math.Clamp(request.Limit ?? DefaultLimit, 1, MaxLimit);

        var rows = await repository.GetTopProductsAsync(
            period.Utc.StartUtc.UtcDateTime, period.Utc.EndUtc.UtcDateTime, limit, ct);

        return new TopProductsDto(
            period.From,
            period.To,
            rows.Select(r => new ProductViewsDto(r.ProductId, r.Views)).ToList());
    }
}