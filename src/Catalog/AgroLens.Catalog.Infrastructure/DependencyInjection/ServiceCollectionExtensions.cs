using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using AgroLens.Catalog.Application.Abstractions;
using AgroLens.Catalog.Infrastructure.Data;
using AgroLens.Catalog.Infrastructure.Data.Repositories;

namespace AgroLens.Catalog.Infrastructure.DependencyInjection;

public static class ServiceCollectionExtensions
{
    public const string ReadinessTag = "ready";

    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Catalog")
            ?? throw new InvalidOperationException("Connection string 'Catalog' not found in configuration.");

        services.AddDbContext<CatalogDbContext>((sp, options) =>
        {
            options.UseNpgsql(connectionString);
        });

        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        return services;
    }

    public static IHealthChecksBuilder AddCatalogHealthChecks(this IHealthChecksBuilder healthChecks)
    {
        healthChecks.AddDbContextCheck<CatalogDbContext>(tags: [ReadinessTag]);
        healthChecks.AddCheck<PendingMigrationsHealthCheck>("catalog-migrations", tags: [ReadinessTag]);
        return healthChecks;
    }
}
