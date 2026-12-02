using AgroLens.BuildingBlocks.Messaging.RabbitMq;
using AgroLens.Vision.Infrastructure.Data;
using AgroLens.Vision.Infrastructure.Detection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace AgroLens.Vision.Infrastructure.Health;

// The service must not report ready while the schema is behind the model.
internal sealed class PendingMigrationsHealthCheck(VisionDbContext dbContext) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        var pending = (await dbContext.Database.GetPendingMigrationsAsync(cancellationToken)).ToList();

        return pending.Count == 0
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy($"Pending migrations: {string.Join(", ", pending)}");
    }
}

internal sealed class ModelHealthCheck(ModelLoadState state) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        var result = state.IsLoaded
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy(state.Error ?? "YOLO model has not been loaded.");

        return Task.FromResult(result);
    }
}

internal sealed class BrokerHealthCheck(RabbitMqConnection connection) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        var amqp = await connection.GetConnectionAsync(cancellationToken);

        return amqp.IsOpen
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy("RabbitMQ connection is closed.");
    }
}
