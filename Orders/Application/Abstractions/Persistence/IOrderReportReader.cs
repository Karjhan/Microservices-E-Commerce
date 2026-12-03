using Domain.Enums;

namespace Application.Abstractions.Persistence;

public interface IOrderReportReader
{
    Task<IReadOnlyList<StatusTotal>> GetStatusTotalsAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct);

    Task<IReadOnlyList<RevenueRow>> GetRevenueRowsAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct);

    Task<IReadOnlyList<BestSellerRow>> GetBestSellersAsync(
        DateTime fromUtc, DateTime toUtc, BestSellerSort sortBy, int limit, CancellationToken ct);

    Task<AwaitingOrders> GetAwaitingActionAsync(DateTime? fromUtc, DateTime? toUtc, int limit, CancellationToken ct);
}

public enum BestSellerSort
{
    Units,
    Revenue
}

public sealed record StatusTotal(OrderStatus Status, string Currency, int Count, decimal Amount);

public sealed record RevenueRow(DateTime CreatedAt, decimal TotalAmount);

public sealed record BestSellerRow(Guid ProductId, string ProductName, int Units, decimal Revenue);

public sealed record AwaitingOrderRow(
    Guid Id,
    DateTime CreatedAt,
    OrderStatus Status,
    decimal TotalAmount,
    string Currency,
    string? RecipientEmail);

public sealed record AwaitingOrders(int Count, IReadOnlyList<AwaitingOrderRow> Items);
