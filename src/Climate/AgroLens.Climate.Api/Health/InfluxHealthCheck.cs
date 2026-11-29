using AgroLens.Climate.Infrastructure.Influx;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace AgroLens.Climate.Api.Health;

public sealed class InfluxHealthCheck(IHttpClientFactory factory, IOptions<InfluxOptions> options) : IHealthCheck
{
    public const string ClientName = "influx-health";

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            var client = factory.CreateClient(ClientName);
            client.BaseAddress = new Uri(options.Value.Url.TrimEnd('/') + "/");
            using var response = await client.GetAsync("health", cancellationToken);
            return response.IsSuccessStatusCode
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Degraded($"InfluxDB health returned {(int)response.StatusCode}");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return HealthCheckResult.Degraded("InfluxDB unreachable", ex);
        }
    }
}
