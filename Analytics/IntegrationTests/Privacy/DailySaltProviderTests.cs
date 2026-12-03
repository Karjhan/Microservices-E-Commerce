using FluentAssertions;
using Infrastructure.Persistence;
using Infrastructure.Privacy;
using IntegrationTests.Helpers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IntegrationTests.Privacy;

public class DailySaltProviderTests(AnalyticsApiFactory factory) : IClassFixture<AnalyticsApiFactory>
{
    private DailySaltProvider NewProvider() =>
        new(factory.Services.GetRequiredService<IServiceScopeFactory>());

    [Fact]
    public async Task A_day_gets_a_random_32_byte_salt()
    {
        var day = new DateOnly(2031, 3, 1);

        var salt = await NewProvider().GetSaltAsync(day, CancellationToken.None);

        salt.Should().HaveCount(32);
        salt.Should().NotBeEquivalentTo(new byte[32]);
    }

    [Fact]
    public async Task Different_days_get_different_salts()
    {
        var provider = NewProvider();

        var first = await provider.GetSaltAsync(new DateOnly(2031, 4, 1), CancellationToken.None);
        var second = await provider.GetSaltAsync(new DateOnly(2031, 4, 2), CancellationToken.None);

        first.Should().NotEqual(second);
    }

    [Fact]
    public async Task The_salt_survives_a_restart()
    {
        var day = new DateOnly(2031, 5, 1);

        var before = await NewProvider().GetSaltAsync(day, CancellationToken.None);
        var after = await NewProvider().GetSaltAsync(day, CancellationToken.None);

        after.Should().Equal(before);
    }

    [Fact]
    public async Task Concurrent_instances_agree_on_one_salt_per_day()
    {
        var day = new DateOnly(2031, 6, 1);

        var salts = await Task.WhenAll(Enumerable.Range(0, 12)
            .Select(_ => Task.Run(() => NewProvider().GetSaltAsync(day, CancellationToken.None))));

        salts.Select(Convert.ToHexString).Distinct().Should().ContainSingle();

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AnalyticsDbContext>();
        (await db.DailyVisitorSalts.CountAsync(s => s.Day == day)).Should().Be(1);
    }

    [Fact]
    public async Task Salts_older_than_yesterday_are_removed_when_a_new_day_starts()
    {
        var provider = NewProvider();
        await provider.GetSaltAsync(new DateOnly(2031, 7, 1), CancellationToken.None);
        await provider.GetSaltAsync(new DateOnly(2031, 7, 2), CancellationToken.None);

        await provider.GetSaltAsync(new DateOnly(2031, 7, 3), CancellationToken.None);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AnalyticsDbContext>();
        var days = await db.DailyVisitorSalts.Where(s => s.Day >= new DateOnly(2031, 7, 1) && s.Day <= new DateOnly(2031, 7, 3))
            .Select(s => s.Day).ToListAsync();
        days.Should().BeEquivalentTo([new DateOnly(2031, 7, 2), new DateOnly(2031, 7, 3)]);
    }
}