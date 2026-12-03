using Infrastructure.Persistence;
using Shared.Security.Audit;

namespace Infrastructure.Audit;

public class EfAuditWriter(AnalyticsDbContext db) : IAuditWriter
{
    public async Task WriteAsync(AuditEntry entry, CancellationToken cancellationToken = default)
    {
        await db.AuditEntries.AddAsync(entry, cancellationToken);
    }

    public async Task WriteStandaloneAsync(AuditEntry entry, CancellationToken cancellationToken = default)
    {
        await db.AuditEntries.AddAsync(entry, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }
}