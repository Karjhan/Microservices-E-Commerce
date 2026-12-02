using Domain.Enums;

namespace Application.Abstractions.Persistence;

public interface IPaymentReportReader
{
    Task<PaymentFigures> GetFiguresAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct);

    /// <summary>Failed and pending payments, newest first. The period is optional.</summary>
    Task<AttentionPayments> GetAttentionAsync(
        DateTime? fromUtc, DateTime? toUtc, int page, int pageSize, CancellationToken ct);
}

public sealed record PaymentFigures(decimal RefundedAmount, int FailedCount, int PendingCount);

public sealed record AttentionPaymentRow(
    Guid Id,
    Guid OrderId,
    decimal Amount,
    string Currency,
    PaymentStatus Status,
    PaymentMethod Method,
    string? FailureReason,
    DateTime CreatedAt);

public sealed record AttentionPayments(int TotalCount, IReadOnlyList<AttentionPaymentRow> Items);
