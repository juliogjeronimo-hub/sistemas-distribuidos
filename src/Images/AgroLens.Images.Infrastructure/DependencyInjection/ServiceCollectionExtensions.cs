using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using AgroLens.Images.Application.Abstractions;
using AgroLens.Images.Infrastructure.Data;
using AgroLens.Images.Infrastructure.Data.Repositories;

namespace AgroLens.Images.Infrastructure.DependencyInjection;

public static class ServiceCollectionExtensions
{
    public const string ReadinessTag = "ready";

    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Images")
            ?? throw new InvalidOperationException("Connection string 'Images' not found in configuration.");

        services.AddDbContext<ImagesDbContext>((sp, options) =>
        {
            options.UseNpgsql(connectionString);
        });

        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        return services;
    }

    public static IHealthChecksBuilder AddImagesHealthChecks(this IHealthChecksBuilder healthChecks)
    {
        healthChecks.AddDbContextCheck<ImagesDbContext>(tags: [ReadinessTag]);
        healthChecks.AddCheck<PendingMigrationsHealthCheck>("images-migrations", tags: [ReadinessTag]);
        return healthChecks;
    }
}
