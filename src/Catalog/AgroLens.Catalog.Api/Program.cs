using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using AgroLens.BuildingBlocks.Auth;
using AgroLens.Catalog.Api.Auth;
using AgroLens.Catalog.Api.Endpoints;
using AgroLens.Catalog.Api.Middleware;
using AgroLens.Catalog.Application.DependencyInjection;
using AgroLens.Catalog.Infrastructure.DependencyInjection;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplicationServices();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddHealthChecks()
    .AddCatalogHealthChecks();
builder.Services.AddAgroLensJwtAuth(builder.Configuration);
builder.Services.AddCatalogAuth(builder.Configuration);

var app = builder.Build();

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseAuthentication();
app.UseAuthorization();

app.ApplyMigrations(app.Environment);

app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains(
        AgroLens.Catalog.Infrastructure.DependencyInjection.ServiceCollectionExtensions.ReadinessTag),
});

app.MapProductEndpoints();

app.Run();

// Exposes the implicit Program type for integration tests (WebApplicationFactory).
public partial class Program;