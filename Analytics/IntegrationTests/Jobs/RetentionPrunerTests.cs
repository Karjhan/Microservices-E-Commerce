using Domain.Enums;
using FluentAssertions;
using Infrastructure.BackgroundJobs;
using Infrastructure.Persistence;
using IntegrationTests.Helpers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static IntegrationTests.Helpers.TrafficSeed;

namespace IntegrationTests.Jobs;

public class RetentionPrunerTests(AnalyticsApiFactory factory) : IClassFixture<AnalyticsApiFactory>
{
    private static readonly DateTime Now = Utc(2026, 12, 2, 12);

    [Fact]
    public async Task Rows_older_than_thirteen_months_are_removed_and_recent_rows_kept()
    {
        await factory.ResetAsync();
        await SeedAsync(factory, db =>
        {
            AddVisit(db, 1, "k_old_session_0000001", Now.AddMonths(-14), ("/old", null, 0), ("/old-2", null, 1));
            AddVisit(db, 2, "k_recent_session_00001", Now.AddMonths(-12), ("/recent", null, 0));
            AddVisit(db, 3, "k_today_session_000001", Now.AddHours(-1), ("/today", null, 0));
            AddSearch(db, Now.AddMonths(-14), SearchSource.Search, "old query", 1);
            AddSearch(db, Now.AddMonths(-2), SearchSource.Search, "recent query", 1);
        });

        using var scope = factory.Services.CreateScope();
        var pruner = scope.ServiceProvider.GetRequiredService<RetentionPruner>();

        var removed = await pruner.PruneAsync(Now, CancellationToken.None);

        removed.Should().BeGreaterThanOrEqualTo(4);
        var db = scope.ServiceProvider.GetRequiredService<AnalyticsDbContext>();
        (await db.PageViews.Select(p => p.Path).ToListAsync()).Should().BeEquivalentTo(["/recent", "/today"]);
        (await db.Visits.CountAsync()).Should().Be(2);
        (await db.SearchQueries.Select(q => q.QueryNormalized).ToListAsync()).Should().Equal("recent query");
    }

    [Fact]
    public async Task A_visit_still_active_inside_the_window_is_kept_with_its_page_views()
    {
        await factory.ResetAsync();
        await SeedAsync(factory, db =>
            AddVisit(db, 1, "k_boundary_session_001", Now.AddMonths(-13).AddMinutes(10), ("/boundary", null, 0)));

        using var scope = factory.Services.CreateScope();
        var pruner = scope.ServiceProvider.GetRequiredService<RetentionPruner>();

        await pruner.PruneAsync(Now, CancellationToken.None);

        var db = scope.ServiceProvider.GetRequiredService<AnalyticsDbContext>();
        (await db.Visits.CountAsync()).Should().Be(1);
        (await db.PageViews.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Salts_older_than_yesterday_are_removed()
    {
        await SeedAsync(factory, db =>
        {
            db.DailyVisitorSalts.Add(new Domain.Entities.DailyVisitorSalt { Day = new DateOnly(2026, 11, 29), Salt = Visitor(9) });
            db.DailyVisitorSalts.Add(new Domain.Entities.DailyVisitorSalt { Day = new DateOnly(2026, 12, 1), Salt = Visitor(8) });
            db.DailyVisitorSalts.Add(new Domain.Entities.DailyVisitorSalt { Day = new DateOnly(2026, 12, 2), Salt = Visitor(7) });
        });

        using var scope = factory.Services.CreateScope();
        var pruner = scope.ServiceProvider.GetRequiredService<RetentionPruner>();

        await pruner.PruneAsync(Now, CancellationToken.None);

        var db = scope.ServiceProvider.GetRequiredService<AnalyticsDbContext>();
        var days = await db.DailyVisitorSalts
            .Where(s => s.Day >= new DateOnly(2026, 11, 29) && s.Day <= new DateOnly(2026, 12, 2))
            .Select(s => s.Day).ToListAsync();
        days.Should().BeEquivalentTo([new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 2)]);
    }

    [Fact]
    public async Task Nothing_to_prune_removes_nothing()
    {
        await factory.ResetAsync();
        await SeedAsync(factory, db => AddVisit(db, 1, "k_fresh_session_000001", Now.AddDays(-1), ("/fresh", null, 0)));

        using var scope = factory.Services.CreateScope();
        var pruner = scope.ServiceProvider.GetRequiredService<RetentionPruner>();

        var removed = await pruner.PruneAsync(Now, CancellationToken.None);

        removed.Should().Be(0);
    }
}