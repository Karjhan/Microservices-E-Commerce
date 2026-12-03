using Shared.Security.Audit;

namespace Application.Abstractions.Persistence;

public interface IAuditReader
{
    Task<AuditPage> GetPageAsync(int page, int pageSize, CancellationToken ct);
}
