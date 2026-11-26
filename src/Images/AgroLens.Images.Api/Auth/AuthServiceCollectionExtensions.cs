using Microsoft.Extensions.Options;
using AgroLens.Images.Application.Abstractions;

namespace AgroLens.Images.Api.Auth;

// Defense-in-depth: the Gateway validates the token and the Images validates it
// again so the service stays independently deployable and secure.
// NOTE: Base JWT authentication is registered by AddAgroLensJwtAuth in Program.
// This extension adds Images-specific authorization policies and scope-checking handler.
internal static class AuthServiceCollectionExtensions
{
    public static IServiceCollection AddImagesAuth(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<AuthOptions>(configuration.GetSection(AuthOptions.SectionName));

        // Add Images-specific authorization policies
        // These override the base policies from BuildingBlocks with more restrictive scope checking
        services.AddAuthorization(options =>
        {
            // ImagesRead: any authenticated user with the scope
            options.AddPolicy(ImagesScopes.Read, policy =>
                policy
                    .RequireAuthenticatedUser()
                    .AddRequirements(new ScopeRequirement(ImagesScopes.Read)));

            // ImagesWrite: scope-based, same as ImagesRead
            options.AddPolicy(ImagesScopes.Write, policy =>
                policy
                    .RequireAuthenticatedUser()
                    .AddRequirements(new ScopeRequirement(ImagesScopes.Write)));
        });

        // Required so the authorization middleware can discover and invoke the
        // handler for ScopeRequirement.
        services.AddSingleton<Microsoft.AspNetCore.Authorization.IAuthorizationHandler,
            ScopeAuthorizationHandler>();

        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, HttpContextCurrentUser>();

        return services;
    }
}
