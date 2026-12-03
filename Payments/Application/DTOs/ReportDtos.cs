namespace Application.DTOs;

public sealed record PaymentsFiguresDto(
    DateOnly From,
    DateOnly To,
    decimal RefundedAmount,
    int FailedCount,
    int PendingCount);

public sealed record PaymentsSummaryDto(
    DateOnly From,
    DateOnly To,
    decimal RefundedAmount,
    int FailedCount,
    int PendingCount,
    PaymentsFiguresDto? Previous);

public sealed record AttentionPaymentDto(
    Guid Id,
    Guid OrderId,
    decimal Amount,
    string Currency,
    string Status,
    string Method,
    string? FailureReason,
    DateTime CreatedAt);
