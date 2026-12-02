using Domain.Entities;
using Domain.Enums;
using Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace IntegrationTests.Helpers;

public static class TrafficSeed
{
    public static readonly Guid ProductOne = Guid.Parse("3f2a0000-0000-0000-0000-000000000001");
    public static readonly Guid ProductTwo = Guid.Parse("3f2a0000-0000-0000-0000-000000000002");

    public static byte[] Visitor(byte seed) => Enumerable.Repeat(seed, 32).ToArray();

    public static DateTime Utc(int year, int month, int day, int hour, int minute = 0) =>
        new(year, month, day, hour, minute, 0, DateTimeKind.Utc);

    public static async Task SeedAsync(AnalyticsApiFactory factory, Action<AnalyticsDbContext> seed)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AnalyticsDbContext>();
        seed(db);
        await db.SaveChangesAsync();
    }

    public static Visit AddVisit(
        AnalyticsDbContext db,
        byte visitor,
        string sessionKey,
        DateTime startedAt,
        params (string Path, Guid? Product, int OffsetMinutes)[] views)
    {
        var visit = Visit.Start(Visitor(visitor), sessionKey, startedAt);
        foreach (var view in views)
        {
            visit.RecordPageView(startedAt.AddMinutes(view.OffsetMinutes), view.Path, view.Product);
        }

        db.Visits.Add(visit);
        return visit;
    }

    public static void AddSearch(
        AnalyticsDbContext db, DateTime at, SearchSource source, string query, int results, int times = 1)
    {
        for (var i = 0; i < times; i++)
        {
            db.SearchQueries.Add(new SearchQuery
            {
                OccurredAt = at.AddMinutes(i),
                Source = source,
                QueryNormalized = query,
                ResultCount = results
            });
        }
    }
}