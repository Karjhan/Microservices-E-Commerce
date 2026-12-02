using Application.Abstractions.Persistence;
using Application.Features.Reports;
using Domain.Enums;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Reports;

public class EfOrderReportReader(OrdersDbContext db) : IOrderReportReader
{
    public async Task<IReadOnlyList<StatusTotal>> GetStatusTotalsAsync(
        DateTime fromUtc, DateTime toUtc, CancellationToken ct)
    {
        var rows = await db.Orders
            .AsNoTracking()
            .Where(o => o.CreatedAt >= fromUtc && o.CreatedAt < toUtc)
            .GroupBy(o => new { o.Status, o.Currency })
            .Select(g => new { g.Key.Status, g.Key.Currency, Count = g.Count(), Amount = g.Sum(o => o.TotalAmount) })
            .ToListAsync(ct);

        return rows.Select(r => new StatusTotal(r.Status, r.Currency, r.Count, r.Amount)).ToList();
    }

    public async Task<IReadOnlyList<RevenueRow>> GetRevenueRowsAsync(
        DateTime fromUtc, DateTime toUtc, CancellationToken ct)
    {
        var rows = await db.Orders
            .AsNoTracking()
            .Where(o => o.CreatedAt >= fromUtc && o.CreatedAt < toUtc)
            .Where(RevenueRules.CountsTowardRevenue)
            .Select(o => new { o.CreatedAt, o.TotalAmount })
            .ToListAsync(ct);

        return rows.Select(r => new RevenueRow(r.CreatedAt, r.TotalAmount)).ToList();
    }

    public async Task<IReadOnlyList<BestSellerRow>> GetBestSellersAsync(
        DateTime fromUtc, DateTime toUtc, BestSellerSort sortBy, int limit, CancellationToken ct)
    {
        var perProduct = db.Orders
            .AsNoTracking()
            .Where(o => o.CreatedAt >= fromUtc && o.CreatedAt < toUtc)
            .Where(RevenueRules.CountsTowardRevenue)
            .SelectMany(o => o.Items)
            .GroupBy(i => i.ProductId)
            .Select(g => new
            {
                ProductId = g.Key,
                ProductName = g.Max(i => i.ProductName),
                Units = g.Sum(i => i.Quantity),
                Revenue = g.Sum(i => i.UnitPrice * i.Quantity)
            });

        var ranked = sortBy == BestSellerSort.Revenue
            ? perProduct.OrderByDescending(p => p.Revenue).ThenByDescending(p => p.Units)
            : perProduct.OrderByDescending(p => p.Units).ThenByDescending(p => p.Revenue);

        var rows = await ranked
            .ThenBy(p => p.ProductName)
            .ThenBy(p => p.ProductId)
            .Take(limit)
            .ToListAsync(ct);

        return rows.Select(r => new BestSellerRow(r.ProductId, r.ProductName, r.Units, r.Revenue)).ToList();
    }

    public async Task<AwaitingOrders> GetAwaitingActionAsync(
        DateTime? fromUtc, DateTime? toUtc, int limit, CancellationToken ct)
    {
        var query = db.Orders
            .AsNoTracking()
            .Where(o => o.Status == OrderStatus.Paid || o.Status == OrderStatus.Processing);

        if (fromUtc.HasValue) query = query.Where(o => o.CreatedAt >= fromUtc.Value);
        if (toUtc.HasValue) query = query.Where(o => o.CreatedAt < toUtc.Value);

        var count = await query.CountAsync(ct);

        var rows = await query
            .OrderBy(o => o.CreatedAt)
            .ThenBy(o => o.Id)
            .Take(limit)
            .Select(o => new { o.Id, o.CreatedAt, o.Status, o.TotalAmount, o.Currency, o.RecipientEmail })
            .ToListAsync(ct);

        return new AwaitingOrders(
            count,
            rows.Select(r => new AwaitingOrderRow(r.Id, r.CreatedAt, r.Status, r.TotalAmount, r.Currency, r.RecipientEmail))
                .ToList());
    }
}
