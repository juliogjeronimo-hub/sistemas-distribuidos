using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using AgroLens.BuildingBlocks.Auth;
using AgroLens.Images.Api.Auth;
using AgroLens.Images.Api.Endpoints;
using AgroLens.Images.Api.Middleware;
using AgroLens.Images.Api.Telemetry;
using AgroLens.Images.Application.DependencyInjection;
using AgroLens.Images.Application.UseCases.Images;
using AgroLens.Images.Infrastructure.DependencyInjection;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

var builder = WebApplication.CreateBuilder(args);

var uploadDefaults = new ImageUploadSettings();
builder.Services.AddSingleton(uploadDefaults with
{
    MaxFileSizeBytes = builder.Configuration.GetValue("Images:MaxFileSizeBytes", uploadDefaults.MaxFileSizeBytes),
    DefaultTimeZone = builder.Configuration["Images:DefaultTimeZone"] ?? uploadDefaults.DefaultTimeZone,
});
builder.Services.AddProblemDetails();
builder.Services.AddApplicationServices();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddHealthChecks()
    .AddImagesHealthChecks();
builder.Services.AddAgroLensJwtAuth(builder.Configuration);
builder.Services.AddImagesAuth(builder.Configuration);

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

app.ApplyMigrations(app.Environment);

app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains(
        AgroLens.Images.Infrastructure.DependencyInjection.ServiceCollectionExtensions.ReadinessTag),
});

app.MapPrometheusScrapingEndpoint();
app.MapImageEndpoints();

app.Run();

// Exposes the implicit Program type for integration tests (WebApplicationFactory).
public partial class Program;