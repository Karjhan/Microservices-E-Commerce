using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Shared.Security.Audit;

namespace Infrastructure.Persistence;

public class AnalyticsDbContext : DbContext
{
    public AnalyticsDbContext(DbContextOptions<AnalyticsDbContext> options)
        : base(options) { }

    public DbSet<Visit> Visits => Set<Visit>();
    public DbSet<PageView> PageViews => Set<PageView>();
    public DbSet<SearchQuery> SearchQueries => Set<SearchQuery>();
    public DbSet<DailyVisitorSalt> DailyVisitorSalts => Set<DailyVisitorSalt>();

    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AnalyticsDbContext).Assembly);
    }
}