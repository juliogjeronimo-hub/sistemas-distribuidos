using AgroLens.BuildingBlocks.Messaging.RabbitMq;
using AgroLens.Vision.Application.DependencyInjection;
using AgroLens.Vision.Infrastructure.DependencyInjection;
using AgroLens.Vision.Infrastructure.Observability;
using AgroLens.Vision.Worker.Configuration;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.AddJsonConsole(options =>
{
    options.IncludeScopes = true;
    options.UseUtcTimestamp = true;
});
builder.Logging.Configure(options =>
    options.ActivityTrackingOptions = ActivityTrackingOptions.TraceId | ActivityTrackingOptions.SpanId);

var visionOptions = VisionOptionsReader.Read(builder.Configuration);

builder.Services.AddVisionApplication(visionOptions);
builder.Services.AddRabbitMqEventBus(builder.Configuration);
builder.Services.AddVisionInfrastructure(builder.Configuration, visionOptions);
builder.Services.AddHealthChecks().AddVisionHealthChecks();
builder.Services.AddOpenTelemetry()
    .ConfigureResource(resource => resource.AddService(
        VisionTelemetry.ServiceName,
        serviceVersion: VisionTelemetry.ServiceVersion))
    .WithMetrics(metrics => metrics
        .AddMeter(VisionTelemetry.MeterName)
        .AddAspNetCoreInstrumentation()
        .AddRuntimeInstrumentation()
        .AddPrometheusExporter());

var app = builder.Build();

app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains(InfrastructureServiceCollectionExtensions.ReadinessTag),
});
app.MapPrometheusScrapingEndpoint();

app.Run();
