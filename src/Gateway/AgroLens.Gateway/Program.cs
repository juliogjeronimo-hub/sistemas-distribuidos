using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using AgroLens.BuildingBlocks.Auth;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

builder.Services.AddHealthChecks();

builder.Services.AddAgroLensJwtAuth(builder.Configuration);

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health/live");
app.MapHealthChecks("/health/ready");

// Endpoint /me returns user info from token (excluded from YARP)
app.MapGet("/me", (HttpContext context) =>
{
    var user = context.User;
    var roles = user.FindAll(Claims.Roles).Select(c => c.Value).ToList();
    var scopeClaim = user.FindFirst(Claims.Scope)?.Value ?? string.Empty;

    return Results.Ok(new
    {
        sub = user.FindFirst("sub")?.Value,
        preferred_username = user.FindFirst("preferred_username")?.Value,
        roles,
        scopes = scopeClaim,
        exp = user.FindFirst("exp")?.Value
    });
}).RequireAuthorization();

app.MapReverseProxy().RequireAuthorization();

app.Run();

// Exposes the implicit Program type for integration tests (WebApplicationFactory).
public partial class Program;