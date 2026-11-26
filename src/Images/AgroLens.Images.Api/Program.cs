using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using AgroLens.BuildingBlocks.Auth;
using AgroLens.Images.Api.Auth;
using AgroLens.Images.Api.Endpoints;
using AgroLens.Images.Api.Middleware;
using AgroLens.Images.Application.DependencyInjection;
using AgroLens.Images.Infrastructure.DependencyInjection;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplicationServices();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddHealthChecks()
    .AddImagesHealthChecks();
builder.Services.AddAgroLensJwtAuth(builder.Configuration);
builder.Services.AddImagesAuth(builder.Configuration);

var app = builder.Build();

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

app.MapProductEndpoints();

app.Run();

// Exposes the implicit Program type for integration tests (WebApplicationFactory).
public partial class Program;