using System.Collections.Concurrent;
using System.Security.Cryptography;
using Application.Abstractions.Privacy;
using Domain.Entities;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Infrastructure.Privacy;

public class DailySaltProvider(IServiceScopeFactory scopeFactory) : IDailySaltProvider
{
    public const int SaltLength = 32;

    private readonly ConcurrentDictionary<DateOnly, byte[]> _cache = new();
    private readonly SemaphoreSlim _gate = new(1, 1);

    public async Task<byte[]> GetSaltAsync(DateOnly day, CancellationToken ct)
    {
        if (_cache.TryGetValue(day, out var cached))
        {
            return cached;
        }

        await _gate.WaitAsync(ct);
        try
        {
            if (_cache.TryGetValue(day, out cached))
            {
                return cached;
            }

            var salt = await LoadOrCreateAsync(day, ct);

            foreach (var stale in _cache.Keys.Where(k => k < day.AddDays(-1)).ToList())
            {
                _cache.TryRemove(stale, out _);
            }

            _cache[day] = salt;
            return salt;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<byte[]> LoadOrCreateAsync(DateOnly day, CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AnalyticsDbContext>();

        var existing = await db.DailyVisitorSalts.AsNoTracking().FirstOrDefaultAsync(s => s.Day == day, ct);
        if (existing is not null)
        {
            return existing.Salt;
        }

        var created = new DailyVisitorSalt { Day = day, Salt = RandomNumberGenerator.GetBytes(SaltLength) };
        db.DailyVisitorSalts.Add(created);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            var winner = await db.DailyVisitorSalts.AsNoTracking().FirstOrDefaultAsync(s => s.Day == day, ct);
            if (winner is null)
            {
                throw;
            }

            return winner.Salt;
        }

        await db.DailyVisitorSalts
            .Where(s => s.Day < day.AddDays(-1))
            .ExecuteDeleteAsync(ct);

        return created.Salt;
    }
}