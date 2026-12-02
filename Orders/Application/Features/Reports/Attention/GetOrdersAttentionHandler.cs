using Application.Abstractions.Persistence;
using Application.DTOs;
using MediatR;
using Shared.Security.Time;

namespace Application.Features.Reports.Attention;

public class GetOrdersAttentionHandler(IOrderReportReader reader, StoreCalendar calendar)
    : IRequestHandler<GetOrdersAttentionQuery, AttentionOrdersDto>
{
    public const int DefaultLimit = 5;
    public const int MaxLimit = 50;

    public async Task<AttentionOrdersDto> Handle(GetOrdersAttentionQuery request, CancellationToken ct)
    {
        if (request.From is null != request.To is null)
        {
            throw new ArgumentException("'from' and 'to' must be given together.");
        }

        DateTime? fromUtc = null;
        DateTime? toUtc = null;
        if (request.From is not null)
        {
            var period = ReportPeriod.Create(request.From, request.To, calendar);
            fromUtc = period.Utc.StartUtc.UtcDateTime;
            toUtc = period.Utc.EndUtc.UtcDateTime;
        }

        var limit = Math.Clamp(request.Limit ?? DefaultLimit, 1, MaxLimit);
        var awaiting = await reader.GetAwaitingActionAsync(fromUtc, toUtc, limit, ct);

        return new AttentionOrdersDto(
            awaiting.Count,
            awaiting.Items
                .Select(o => new AttentionOrderDto(
                    o.Id, o.CreatedAt, o.Status.ToString(), o.TotalAmount, o.Currency, o.RecipientEmail))
                .ToList());
    }
}
