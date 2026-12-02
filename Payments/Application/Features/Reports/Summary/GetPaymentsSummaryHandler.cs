using Application.Abstractions.Persistence;
using Application.DTOs;
using MediatR;
using Shared.Security.Time;

namespace Application.Features.Reports.Summary;

public class GetPaymentsSummaryHandler(IPaymentReportReader reader, StoreCalendar calendar)
    : IRequestHandler<GetPaymentsSummaryQuery, PaymentsSummaryDto>
{
    public async Task<PaymentsSummaryDto> Handle(GetPaymentsSummaryQuery request, CancellationToken ct)
    {
        var period = ReportPeriod.Create(request.From, request.To, calendar);
        var current = await ComputeAsync(period, ct);

        PaymentsFiguresDto? previous = null;
        if (request.ComparePrevious)
        {
            previous = await ComputeAsync(period.Previous(calendar), ct);
        }

        return new PaymentsSummaryDto(
            current.From, current.To, current.RefundedAmount, current.FailedCount, current.PendingCount, previous);
    }

    private async Task<PaymentsFiguresDto> ComputeAsync(ReportPeriod period, CancellationToken ct)
    {
        var figures = await reader.GetFiguresAsync(
            period.Utc.StartUtc.UtcDateTime, period.Utc.EndUtc.UtcDateTime, ct);

        return new PaymentsFiguresDto(
            period.From, period.To, figures.RefundedAmount, figures.FailedCount, figures.PendingCount);
    }
}
