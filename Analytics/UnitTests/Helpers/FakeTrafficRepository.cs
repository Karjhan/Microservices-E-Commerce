using Application.Abstractions.Persistence;
using Domain.Entities;

namespace UnitTests.Helpers;

public sealed class FakeTrafficRepository : ITrafficRepository
{
    public List<Visit> Visits { get; } = [];
    public List<SearchQuery> Searches { get; } = [];
    public int SaveCalls { get; private set; }

    public Task<Visit?> FindLatestVisitAsync(byte[] visitorHash, string sessionKey, CancellationToken ct) =>
        Task.FromResult(Visits
            .Where(v => v.SessionKey == sessionKey && v.VisitorHash.SequenceEqual(visitorHash))
            .OrderByDescending(v => v.LastSeenAt)
            .FirstOrDefault());

    public void AddVisit(Visit visit) => Visits.Add(visit);

    public void AddSearchQuery(SearchQuery query) => Searches.Add(query);

    public Task SaveChangesAsync(CancellationToken ct)
    {
        SaveCalls++;
        return Task.CompletedTask;
    }

    public Task<TrafficTotals> GetTotalsAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<DateTime>> GetVisitStartsAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<DateTime>> GetPageViewTimesAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<ProductViewRow>> GetTopProductsAsync(DateTime fromUtc, DateTime toUtc, int limit, CancellationToken ct) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<SearchRow>> GetTopSearchesAsync(
        DateTime fromUtc, DateTime toUtc, int limit, bool zeroResultOnly, CancellationToken ct) =>
        throw new NotSupportedException();
}