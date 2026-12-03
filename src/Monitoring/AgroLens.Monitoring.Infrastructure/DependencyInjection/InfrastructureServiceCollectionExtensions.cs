using AgroLens.Monitoring.Application.Abstractions;
using AgroLens.Monitoring.Infrastructure.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AgroLens.Monitoring.Infrastructure.DependencyInjection;

public static class InfrastructureServiceCollectionExtensions
{
    // Budget for one source call, retries included.
    private static readonly TimeSpan TotalTimeout = TimeSpan.FromSeconds(4);
    private static readonly TimeSpan AttemptTimeout = TimeSpan.FromSeconds(2);

    public static IServiceCollection AddInfrastructureServices(
        this IServiceCollection services, IConfiguration configuration)
    {
        var climateUrl = RequireBaseUrl(configuration, "Monitoring:ClimateBaseUrl");
        var imagesUrl = RequireBaseUrl(configuration, "Monitoring:ImagesBaseUrl");

        services.AddTransient<CallerContextHandler>();

        services.AddHttpClient<IClimateClient, ClimateClient>(client =>
            {
                client.BaseAddress = climateUrl;
                client.Timeout = Timeout.InfiniteTimeSpan;
            })
            .AddHttpMessageHandler<CallerContextHandler>()
            .AddStandardResilienceHandler(options => ConfigureTimeouts(options));

        services.AddHttpClient<IImagesClient, ImagesClient>(client =>
            {
                client.BaseAddress = imagesUrl;
                client.Timeout = Timeout.InfiniteTimeSpan;
            })
            .AddHttpMessageHandler<CallerContextHandler>()
            .AddStandardResilienceHandler(options => ConfigureTimeouts(options));

        return services;
    }

    private static void ConfigureTimeouts(Microsoft.Extensions.Http.Resilience.HttpStandardResilienceOptions options)
    {
        options.TotalRequestTimeout.Timeout = TotalTimeout;
        options.AttemptTimeout.Timeout = AttemptTimeout;
    }

    private static Uri RequireBaseUrl(IConfiguration configuration, string key)
    {
        var value = configuration[key]
            ?? throw new InvalidOperationException($"Configuration key '{key}' is required.");
        return new Uri(value.TrimEnd('/') + "/", UriKind.Absolute);
    }
}
