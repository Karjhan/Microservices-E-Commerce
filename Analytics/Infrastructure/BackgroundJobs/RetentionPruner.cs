using Infrastructure.Configuration;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Infrastructure.BackgroundJobs;

public class RetentionPruner(AnalyticsDbContext db, IOptions<RetentionOptions> options)
{
    public async Task<int> PruneAsync(DateTime nowUtc, CancellationToken ct)
    {
        var cutoff = nowUtc.AddMonths(-options.Value.Months);

        var pageViews = await db.PageViews.Where(p => p.OccurredAt < cutoff).ExecuteDeleteAsync(ct);
        var visits = await db.Visits.Where(v => v.LastSeenAt < cutoff).ExecuteDeleteAsync(ct);
        var searches = await db.SearchQueries.Where(q => q.OccurredAt < cutoff).ExecuteDeleteAsync(ct);

        var saltCutoff = DateOnly.FromDateTime(nowUtc).AddDays(-1);
        var salts = await db.DailyVisitorSalts.Where(s => s.Day < saltCutoff).ExecuteDeleteAsync(ct);

        return pageViews + visits + searches + salts;
    }
}