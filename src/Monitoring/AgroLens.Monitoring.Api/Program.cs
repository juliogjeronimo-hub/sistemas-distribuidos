using AgroLens.BuildingBlocks.Auth;
using AgroLens.Monitoring.Api.Endpoints;
using AgroLens.Monitoring.Api.Http;
using AgroLens.Monitoring.Application.Abstractions;
using AgroLens.Monitoring.Application.DependencyInjection;
using AgroLens.Monitoring.Application.UseCases.Timelines;
using AgroLens.Monitoring.Infrastructure.DependencyInjection;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();
builder.Services.AddAgroLensJwtAuth(builder.Configuration);

builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<ICallerContext, HttpCallerContext>();
builder.Services.AddSingleton(builder.Configuration.GetSection("Monitoring").Get<MonitoringSettings>() ?? new MonitoringSettings());
builder.Services.AddApplicationServices();
builder.Services.AddInfrastructureServices(builder.Configuration);

var app = builder.Build();

app.UseExceptionHandler();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready");

app.MapTimelineEndpoints();

app.Run();

// Exposes the implicit Program type for integration tests (WebApplicationFactory).
public partial class Program;
