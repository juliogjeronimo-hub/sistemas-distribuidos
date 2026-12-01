using AgroLens.BuildingBlocks.Auth;
using AgroLens.Climate.Api.Endpoints;
using AgroLens.Climate.Api.Health;
using AgroLens.Climate.Api.Middleware;
using AgroLens.Climate.Api.Telemetry;
using AgroLens.Climate.Application.DependencyInjection;
using AgroLens.Climate.Infrastructure.DependencyInjection;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.AddApplicationServices();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddHttpClient(InfluxHealthCheck.ClientName, client => client.Timeout = TimeSpan.FromSeconds(2));
builder.Services.AddHealthChecks()
    .AddCheck<InfluxHealthCheck>("influxdb", failureStatus: HealthStatus.Degraded);
builder.Services.AddAgroLensJwtAuth(builder.Configuration);

var telemetry = builder.Configuration.GetSection(TelemetryOptions.SectionName).Get<TelemetryOptions>()
    ?? new TelemetryOptions();
builder.Services.AddOpenTelemetry()
    .ConfigureResource(resource => resource.AddService(telemetry.ServiceName, serviceVersion: telemetry.ServiceVersion))
    .WithTracing(tracing => tracing
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation())
    .WithMetrics(metrics => metrics
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        .AddRuntimeInstrumentation()
        .AddPrometheusExporter());

var app = builder.Build();

app.UseExceptionHandler();
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready");

app.MapTemperatureEndpoints();

app.MapPrometheusScrapingEndpoint();

app.Run();

// Exposes the implicit Program type for integration tests (WebApplicationFactory).
public partial class Program;
