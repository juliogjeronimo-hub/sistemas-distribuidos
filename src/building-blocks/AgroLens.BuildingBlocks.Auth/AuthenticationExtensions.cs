using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Security.Claims;

namespace AgroLens.BuildingBlocks.Auth;

/// <summary>
/// Authentication configuration options for AgroLens services.
/// Uses the Authority URL from the issuer (ValidIssuer), which automatically resolves
/// the .well-known/openid-configuration endpoint for metadata discovery.
/// </summary>
public class AuthOptions
{
    public const string SectionName = "Auth";

    /// <summary>
    /// The issuer URL (e.g., "http://keycloak:8080/realms/agrolens").
    /// Used as the Authority for automatic metadata discovery.
    /// </summary>
    public string ValidIssuer { get; set; } = string.Empty;
    
    /// <summary>
    /// The expected audience in the token (e.g., "agrolens-api").
    /// </summary>
    public string Audience { get; set; } = string.Empty;
    
    /// <summary>
    /// Whether HTTPS is required for metadata discovery.
    /// Set to false in development when using HTTP.
    /// </summary>
    public bool RequireHttpsMetadata { get; set; } = true;
}

/// <summary>
/// Extension methods for configuring AgroLens JWT authentication and authorization.
/// </summary>
public static class AuthenticationExtensions
{
    /// <summary>
    /// Adds AgroLens JWT authentication and authorization to the service collection.
    /// Reads configuration from the "Auth" section and registers authorization policies
    /// based on scopes (via "scope" claim) and roles (via "roles" claim).
    /// </summary>
    public static IServiceCollection AddAgroLensJwtAuth(this IServiceCollection services, IConfiguration configuration)
    {
        var authOptions = configuration.GetSection(AuthOptions.SectionName).Get<AuthOptions>()
            ?? throw new InvalidOperationException($"Configuration section '{AuthOptions.SectionName}' is missing.");

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.Authority = authOptions.ValidIssuer;
                options.Audience = authOptions.Audience;
                options.RequireHttpsMetadata = authOptions.RequireHttpsMetadata;
                options.MapInboundClaims = false;
                // With MapInboundClaims disabled, RequireRole/IsInRole would look for the long
                // ClaimTypes.Role URI; the realm-roles mapper emits roles in the "roles" claim.
                options.TokenValidationParameters.RoleClaimType = Claims.Roles;
                options.TokenValidationParameters.NameClaimType = "preferred_username";
                options.TokenValidationParameters.ClockSkew = TimeSpan.FromSeconds(30);
            });

        services.AddAuthorization(options =>
        {
            options.AddPolicy(Policies.ImagesRead, policy => policy
                .RequireAuthenticatedUser()
                .RequireAssertion(ctx => HasScope(ctx, "images.read"))
                .RequireClaim(Claims.Roles, "viewer"));
            options.AddPolicy(Policies.ImagesWrite, policy => policy
                .RequireAuthenticatedUser()
                .RequireAssertion(ctx => HasScope(ctx, "images.write"))
                .RequireClaim(Claims.Roles, "uploader"));
            options.AddPolicy(Policies.ClimateRead, policy => policy
                .RequireAuthenticatedUser()
                .RequireAssertion(ctx => HasScope(ctx, "climate.read"))
                .RequireClaim(Claims.Roles, "viewer"));
            options.AddPolicy(Policies.MonitoringRead, policy => policy
                .RequireAuthenticatedUser()
                .RequireAssertion(ctx => HasScope(ctx, "monitoring.read"))
                .RequireClaim(Claims.Roles, "viewer"));

            options.AddPolicy(Policies.AdminOnly, policy =>
                policy.RequireClaim(Claims.Roles, "admin"));
        });

        return services;
    }

    private static bool HasScope(AuthorizationHandlerContext context, string requiredScope)
    {
        var scopeClaim = context.User.FindFirst(Claims.Scope);
        if (scopeClaim == null) return false;

        var scopes = scopeClaim.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return scopes.Contains(requiredScope);
    }
}