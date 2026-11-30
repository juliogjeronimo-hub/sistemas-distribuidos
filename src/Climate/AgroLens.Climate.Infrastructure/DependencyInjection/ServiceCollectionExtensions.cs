using AgroLens.Climate.Application.Abstractions;
using AgroLens.Climate.Infrastructure.Influx;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace AgroLens.Climate.Infrastructure.DependencyInjection;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<InfluxOptions>()
            .Bind(configuration.GetSection(InfluxOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<InfluxOptions>, InfluxOptionsValidator>();
        services.AddTransient<InfluxTokenHandler>();

        var influx = configuration.GetSection(InfluxOptions.SectionName).Get<InfluxOptions>() ?? new InfluxOptions();
        var total = TimeSpan.FromSeconds(Math.Clamp(influx.TimeoutSeconds, 1, 60));

        var http = services.AddHttpClient<ITemperatureReader, InfluxV2TemperatureReader>((sp, client) =>
            {
                var settings = sp.GetRequiredService<IOptions<InfluxOptions>>().Value;
                client.BaseAddress = new Uri(settings.Url.TrimEnd('/') + "/");
                client.Timeout = Timeout.InfiniteTimeSpan;
            })
            .AddHttpMessageHandler<InfluxTokenHandler>();

        if (!influx.ResilienceEnabled)
        {
            return services;
        }

        http.AddStandardResilienceHandler(resilience =>
        {
            resilience.TotalRequestTimeout.Timeout = total;
            resilience.AttemptTimeout.Timeout = total < TimeSpan.FromSeconds(2) ? total / 2 : TimeSpan.FromSeconds(2);
            resilience.Retry.MaxRetryAttempts = 2;
            resilience.Retry.UseJitter = true;
            resilience.CircuitBreaker.FailureRatio = 0.5;
            resilience.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(30);
            resilience.CircuitBreaker.MinimumThroughput = 10;
            resilience.CircuitBreaker.BreakDuration = TimeSpan.FromSeconds(15);
        });

        return services;
    }
}
