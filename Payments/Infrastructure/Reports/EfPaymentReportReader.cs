using Application.Abstractions.Persistence;
using Domain.Enums;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Reports;

public class EfPaymentReportReader(PaymentsDbContext db) : IPaymentReportReader
{
    public async Task<PaymentFigures> GetFiguresAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct)
    {
        var refunded = await db.PaymentTransactions
            .AsNoTracking()
            .Where(t => t.Type == TransactionType.Refund && t.Success)
            .Where(t => t.CreatedAt >= fromUtc && t.CreatedAt < toUtc)
            .SumAsync(t => t.Amount, ct);

        var counts = await db.Payments
            .AsNoTracking()
            .Where(p => p.CreatedAt >= fromUtc && p.CreatedAt < toUtc)
            .Where(p => p.Status == PaymentStatus.Failed || p.Status == PaymentStatus.Pending)
            .GroupBy(p => p.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        return new PaymentFigures(
            refunded,
            counts.Where(c => c.Status == PaymentStatus.Failed).Sum(c => c.Count),
            counts.Where(c => c.Status == PaymentStatus.Pending).Sum(c => c.Count));
    }

    public async Task<AttentionPayments> GetAttentionAsync(
        DateTime? fromUtc, DateTime? toUtc, int page, int pageSize, CancellationToken ct)
    {
        var query = db.Payments
            .AsNoTracking()
            .Where(p => p.Status == PaymentStatus.Failed || p.Status == PaymentStatus.Pending);

        if (fromUtc.HasValue) query = query.Where(p => p.CreatedAt >= fromUtc.Value);
        if (toUtc.HasValue) query = query.Where(p => p.CreatedAt < toUtc.Value);

        var total = await query.CountAsync(ct);

        var rows = await query
            .OrderByDescending(p => p.CreatedAt)
            .ThenByDescending(p => p.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(p => new
            {
                p.Id, p.OrderId, p.Amount, p.Currency, p.Status, p.Method, p.FailureReason, p.CreatedAt
            })
            .ToListAsync(ct);

        return new AttentionPayments(
            total,
            rows.Select(r => new AttentionPaymentRow(
                    r.Id, r.OrderId, r.Amount, r.Currency, r.Status, r.Method, r.FailureReason, r.CreatedAt))
                .ToList());
    }
}
