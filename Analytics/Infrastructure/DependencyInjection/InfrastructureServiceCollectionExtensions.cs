using Application.Abstractions.Filtering;
using Application.Abstractions.Persistence;
using Application.Abstractions.Privacy;
using Infrastructure.Audit;
using Infrastructure.BackgroundJobs;
using Infrastructure.Bots;
using Infrastructure.Configuration;
using Infrastructure.Observability;
using Infrastructure.Persistence;
using Infrastructure.Persistence.Repositories;
using Infrastructure.Privacy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shared.Security.Audit;

namespace Infrastructure.DependencyInjection;

public static class InfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration config)
    {
        services.Configure<DatabaseOptions>(config.GetSection("Database"));
        services.Configure<RetentionOptions>(config.GetSection(RetentionOptions.SectionName));

        services.AddDbContext<AnalyticsDbContext>((sp, options) =>
        {
            var dbOptions = sp
                .GetRequiredService<IOptions<DatabaseOptions>>()
                .Value;

            options.UseNpgsql(dbOptions.ConnectionString);
        });

        services.AddSingleton(TimeProvider.System);

        services.AddScoped<ITrafficRepository, TrafficRepository>();
        services.AddScoped<IAuditWriter, EfAuditWriter>();
        services.AddScoped<IAuditReader, EfAuditReader>();

        services.AddSingleton<IBotDetector, BotDetector>();
        services.AddSingleton<IVisitorHasher, VisitorHasher>();
        services.AddSingleton<IDailySaltProvider, DailySaltProvider>();

        services.AddScoped<RetentionPruner>();
        services.AddHostedService<RetentionJob>();

        services.AddObservability(config);

        return services;
    }
}