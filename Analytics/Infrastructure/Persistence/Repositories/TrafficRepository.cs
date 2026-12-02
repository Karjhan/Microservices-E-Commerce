using Application.Abstractions.Persistence;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Repositories;

public class TrafficRepository(AnalyticsDbContext db) : ITrafficRepository
{
    public Task<Visit?> FindLatestVisitAsync(byte[] visitorHash, string sessionKey, CancellationToken ct) =>
        db.Visits
            .Where(v => v.SessionKey == sessionKey && v.VisitorHash == visitorHash)
            .OrderByDescending(v => v.LastSeenAt)
            .FirstOrDefaultAsync(ct);

    public void AddVisit(Visit visit) => db.Visits.Add(visit);

    public void AddSearchQuery(SearchQuery query) => db.SearchQueries.Add(query);

    public Task SaveChangesAsync(CancellationToken ct) => db.SaveChangesAsync(ct);

    public async Task<TrafficTotals> GetTotalsAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct)
    {
        var visits = db.Visits.AsNoTracking().Where(v => v.StartedAt >= fromUtc && v.StartedAt < toUtc);

        var visitCount = await visits.CountAsync(ct);
        var uniqueVisitors = await visits.Select(v => v.VisitorHash).Distinct().CountAsync(ct);
        var pageViews = await db.PageViews.AsNoTracking()
            .CountAsync(p => p.OccurredAt >= fromUtc && p.OccurredAt < toUtc, ct);

        return new TrafficTotals(visitCount, uniqueVisitors, pageViews);
    }

    public async Task<IReadOnlyList<DateTime>> GetVisitStartsAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct) =>
        await db.Visits.AsNoTracking()
            .Where(v => v.StartedAt >= fromUtc && v.StartedAt < toUtc)
            .Select(v => v.StartedAt)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<DateTime>> GetPageViewTimesAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct) =>
        await db.PageViews.AsNoTracking()
            .Where(p => p.OccurredAt >= fromUtc && p.OccurredAt < toUtc)
            .Select(p => p.OccurredAt)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<ProductViewRow>> GetTopProductsAsync(
        DateTime fromUtc, DateTime toUtc, int limit, CancellationToken ct) =>
        await db.PageViews.AsNoTracking()
            .Where(p => p.ProductId != null && p.OccurredAt >= fromUtc && p.OccurredAt < toUtc)
            .GroupBy(p => p.ProductId)
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key)
            .Take(limit)
            .Select(g => new ProductViewRow(g.Key!.Value, g.Count()))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<SearchRow>> GetTopSearchesAsync(
        DateTime fromUtc, DateTime toUtc, int limit, bool zeroResultOnly, CancellationToken ct)
    {
        var queries = db.SearchQueries.AsNoTracking()
            .Where(q => q.OccurredAt >= fromUtc && q.OccurredAt < toUtc);

        if (zeroResultOnly)
        {
            queries = queries.Where(q => q.ResultCount == 0);
        }

        return await queries
            .GroupBy(q => new { q.Source, q.QueryNormalized })
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key.QueryNormalized)
            .ThenBy(g => g.Key.Source)
            .Take(limit)
            .Select(g => new SearchRow(g.Key.Source, g.Key.QueryNormalized, g.Count()))
            .ToListAsync(ct);
    }
}