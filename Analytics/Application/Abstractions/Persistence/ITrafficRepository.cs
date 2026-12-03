using Domain.Entities;
using Domain.Enums;

namespace Application.Abstractions.Persistence;

public record TrafficTotals(int Visits, int UniqueVisitors, int PageViews);

public record ProductViewRow(Guid ProductId, int Views);

public record SearchRow(SearchSource Source, string Query, int Count);

public interface ITrafficRepository
{
    Task<Visit?> FindLatestVisitAsync(byte[] visitorHash, string sessionKey, CancellationToken ct);

    void AddVisit(Visit visit);

    void AddSearchQuery(SearchQuery query);

    Task SaveChangesAsync(CancellationToken ct);

    Task<TrafficTotals> GetTotalsAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct);

    Task<IReadOnlyList<DateTime>> GetVisitStartsAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct);

    Task<IReadOnlyList<DateTime>> GetPageViewTimesAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct);

    Task<IReadOnlyList<ProductViewRow>> GetTopProductsAsync(DateTime fromUtc, DateTime toUtc, int limit, CancellationToken ct);

    Task<IReadOnlyList<SearchRow>> GetTopSearchesAsync(
        DateTime fromUtc, DateTime toUtc, int limit, bool zeroResultOnly, CancellationToken ct);
}
