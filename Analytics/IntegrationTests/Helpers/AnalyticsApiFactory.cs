using Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shared.Security.TestSupport;
using Testcontainers.PostgreSql;

namespace IntegrationTests.Helpers;

public class AnalyticsApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder()
        .WithImage("postgres:17")
        .WithDatabase("analytics_test")
        .WithUsername("postgres")
        .WithPassword("postgres")
        .Build();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
    }

    public new async Task DisposeAsync()
    {
        await _postgres.DisposeAsync();
    }

    public string ConnectionString => _postgres.GetConnectionString();

    public async Task ResetAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AnalyticsDbContext>();

        await db.PageViews.ExecuteDeleteAsync();
        await db.Visits.ExecuteDeleteAsync();
        await db.SearchQueries.ExecuteDeleteAsync();
        await db.AuditEntries.ExecuteDeleteAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Database:ConnectionString"] = _postgres.GetConnectionString(),
                ["Analytics:RateLimit:PermitLimit"] = "1000"
            });
        });

        builder.ConfigureServices(services =>
        {
            using var provider = services.BuildServiceProvider();
            using var scope = provider.CreateScope();
            scope.ServiceProvider.GetRequiredService<AnalyticsDbContext>().Database.Migrate();
        });
    }
}

public abstract class IntegrationTestBase : IClassFixture<AnalyticsApiFactory>
{
    protected readonly HttpClient Client;
    protected readonly AnalyticsApiFactory Factory;

    protected IntegrationTestBase(AnalyticsApiFactory factory)
    {
        Factory = factory;
        Client = factory.CreateClient().AsAdmin();
    }
}