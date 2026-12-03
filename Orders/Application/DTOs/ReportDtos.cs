namespace Application.DTOs;

public sealed record StatusCountDto(string Status, int Count);

public sealed record SalesFiguresDto(
    DateOnly From,
    DateOnly To,
    decimal GrossRevenue,
    int OrderCount,
    decimal AverageOrderValue,
    IReadOnlyList<StatusCountDto> OrdersByStatus);

public sealed record SalesSummaryDto(
    DateOnly From,
    DateOnly To,
    string Currency,
    decimal GrossRevenue,
    int OrderCount,
    decimal AverageOrderValue,
    IReadOnlyList<StatusCountDto> OrdersByStatus,
    SalesFiguresDto? Previous);

public sealed record RevenuePointDto(DateOnly Date, decimal Revenue, int OrderCount);

public sealed record RevenueSeriesDto(
    DateOnly From,
    DateOnly To,
    string Bucket,
    IReadOnlyList<RevenuePointDto> Points);

public sealed record BestSellerDto(Guid ProductId, string ProductName, int Units, decimal Revenue);

public sealed record BestSellersDto(
    DateOnly From,
    DateOnly To,
    string SortBy,
    IReadOnlyList<BestSellerDto> Items);

public sealed record AttentionOrderDto(
    Guid Id,
    DateTime CreatedAt,
    string Status,
    decimal TotalAmount,
    string Currency,
    string? RecipientEmail);

public sealed record AttentionOrdersDto(int Count, IReadOnlyList<AttentionOrderDto> Items);
