using Application.Abstractions.Persistence;
using Application.DTOs;
using MediatR;
using Shared.Security.Time;

namespace Application.Features.Reports.Attention;

public class GetPaymentsAttentionHandler(IPaymentReportReader reader, StoreCalendar calendar)
    : IRequestHandler<GetPaymentsAttentionQuery, PaginatedListDto<AttentionPaymentDto>>
{
    public const int DefaultPageSize = 25;
    public const int MaxPageSize = 100;

    public async Task<PaginatedListDto<AttentionPaymentDto>> Handle(
        GetPaymentsAttentionQuery request, CancellationToken ct)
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

        var page = request.Page is null or < 1 ? 1 : request.Page.Value;
        var pageSize = request.PageSize is null or < 1 ? DefaultPageSize : Math.Min(request.PageSize.Value, MaxPageSize);

        var result = await reader.GetAttentionAsync(fromUtc, toUtc, page, pageSize, ct);

        return new PaginatedListDto<AttentionPaymentDto>
        {
            Items = result.Items
                .Select(p => new AttentionPaymentDto(
                    p.Id, p.OrderId, p.Amount, p.Currency, p.Status.ToString(), p.Method.ToString(),
                    p.FailureReason, p.CreatedAt))
                .ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = result.TotalCount
        };
    }
}
