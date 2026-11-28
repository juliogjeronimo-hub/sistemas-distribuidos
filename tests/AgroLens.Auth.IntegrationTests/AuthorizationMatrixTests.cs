using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using AgroLens.BuildingBlocks.Auth;
using Xunit;

namespace AgroLens.Auth.IntegrationTests;

/// <summary>
/// Authorization matrix (anonymous, alice, bob, agrolens-cli) x (/me, /images/v1/images)
/// against the real BuildingBlocks.Auth policies, using locally-signed JWTs.
/// bob has only "uploader" and agrolens-cli has no user roles, so both get 403 on reads.
/// </summary>
public sealed class AuthorizationMatrixTests
{
    private const string TestIssuer = "http://test-issuer";
    private const string TestAudience = "agrolens-api";
    private const string TestSecret = "this-is-a-test-secret-key-that-is-long-enough-for-hs256-signing";

    private static readonly SecurityKey TestKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestSecret));
    private static readonly SigningCredentials TestSigningCredentials = new(TestKey, SecurityAlgorithms.HmacSha256);

    // ── Test data: identities ──────────────────────────────────────────────────

    private static class Anonymous
    {
        public static string? Token => null;
        public const string Identity = "anonymous";
    }

    private static class Alice
    {
        public const string UserId = "alice-user-id";
        public const string Username = "alice";
        public const string Role = "viewer";
        public const string Scope = "images.read climate.read monitoring.read";
        public const string Identity = "alice";

        public static string Token => GenerateToken(UserId, Username, new[] { Role }, Scope);
    }

    private static class Bob
    {
        public const string UserId = "bob-user-id";
        public const string Username = "bob";
        public const string Role = "uploader";
        public const string Scope = "images.read images.write climate.read monitoring.read";
        public const string Identity = "bob";

        public static string Token => GenerateToken(UserId, Username, new[] { Role }, Scope);
    }

    private static class AgroLensCli
    {
        public const string ClientId = "agrolens-cli";
        public const string Scope = "images.read images.write climate.read monitoring.read";
        public const string Identity = "agrolens-cli";

        public static string Token => GenerateToken(ClientId, ClientId, Array.Empty<string>(), Scope);
    }

    // ── Tests: /me endpoint (requires any valid token) ────────────────────────

    [Theory]
    [InlineData("anonymous", HttpStatusCode.Unauthorized)]
    [InlineData("alice", HttpStatusCode.OK)]
    [InlineData("bob", HttpStatusCode.OK)]
    [InlineData("agrolens-cli", HttpStatusCode.OK)]
    public async Task GetMeEndpoint_WithVariousIdentities_ReturnsExpectedStatus(
        string identity,
        HttpStatusCode expectedStatus)
    {
        using var server = BuildTestServer();
        using var client = server.CreateClient();

        var token = GetTokenForIdentity(identity);
        var request = new HttpRequestMessage(HttpMethod.Get, "/me");

        if (token != null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        var response = await client.SendAsync(request);

        Assert.Equal(expectedStatus, response.StatusCode);
    }

    [Theory]
    [InlineData("anonymous", HttpStatusCode.Unauthorized)]
    [InlineData("alice", HttpStatusCode.OK)]
    [InlineData("bob", HttpStatusCode.Forbidden)]
    [InlineData("agrolens-cli", HttpStatusCode.Forbidden)]
    public async Task GetImagesEndpoint_WithVariousIdentities_ReturnsExpectedStatus(
        string identity,
        HttpStatusCode expectedStatus)
    {
        using var server = BuildTestServer();
        using var client = server.CreateClient();

        var token = GetTokenForIdentity(identity);
        var request = new HttpRequestMessage(HttpMethod.Get, "/images/v1/images");

        if (token != null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        var response = await client.SendAsync(request);

        Assert.Equal(expectedStatus, response.StatusCode);
    }

    // ── Tests: Health check (should be accessible without token) ──────────────

    [Theory]
    [InlineData("anonymous")]
    [InlineData("alice")]
    [InlineData("bob")]
    [InlineData("agrolens-cli")]
    public async Task HealthCheckEndpoint_IsAccessibleWithoutAuth(string identity)
    {
        using var server = BuildTestServer();
        using var client = server.CreateClient();

        var token = GetTokenForIdentity(identity);
        var request = new HttpRequestMessage(HttpMethod.Get, "/health/live");

        if (token != null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // ── Helpers ────────────────────────────────────────────────────────────────

    private static string? GetTokenForIdentity(string identity) => identity switch
    {
        Anonymous.Identity => null,
        Alice.Identity => Alice.Token,
        Bob.Identity => Bob.Token,
        AgroLensCli.Identity => AgroLensCli.Token,
        _ => throw new ArgumentException($"Unknown identity: {identity}")
    };

    private static TestServer BuildTestServer()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();

        // Configure auth to accept our test-signed tokens
        builder.Services.AddAgroLensJwtAuth(
            new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Auth:Authority"] = TestIssuer,
                    ["Auth:Audience"] = TestAudience,
                    ["Auth:RequireHttpsMetadata"] = "false"
                })
                .Build());

        builder.Services.AddHealthChecks();

        // Configure JWT bearer to accept our test key
        builder.Services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
        {
            options.Authority = TestIssuer;
            options.Audience = TestAudience;
            options.RequireHttpsMetadata = false;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidIssuer = TestIssuer,
                ValidAudience = TestAudience,
                IssuerSigningKey = TestKey,
                ValidateIssuerSigningKey = true,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.Zero
            };
        });

        var app = builder.Build();

        app.UseAuthentication();
        app.UseAuthorization();

        app.MapHealthChecks("/health/live");

        // Mimics the /me endpoint from Gateway
        app.MapGet("/me", (HttpContext context) =>
        {
            var user = context.User;
            var roles = user.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList();
            var scopeClaim = user.FindFirst("scope")?.Value ?? string.Empty;

            return Results.Ok(new
            {
                sub = user.FindFirst(ClaimTypes.NameIdentifier)?.Value,
                preferred_username = user.FindFirst("preferred_username")?.Value,
                roles,
                scopes = scopeClaim,
                exp = user.FindFirst(ClaimTypes.Expiration)?.Value
            });
        }).RequireAuthorization();

        app.MapGet("/images/v1/images", () => Results.Ok(new { Items = Array.Empty<object>() }))
            .RequireAuthorization(Policies.ImagesRead);

        app.StartAsync().GetAwaiter().GetResult();
        return app.GetTestServer();
    }

    private static string GenerateToken(
        string subject,
        string preferred_username,
        string[] roles,
        string scope)
    {
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, subject),
            new("preferred_username", preferred_username),
            new(JwtRegisteredClaimNames.Iat, DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new(JwtRegisteredClaimNames.Exp, DateTimeOffset.UtcNow.AddMinutes(5).ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new(JwtRegisteredClaimNames.Iss, TestIssuer),
            new(JwtRegisteredClaimNames.Aud, TestAudience),
            new("scope", scope)
        };

        foreach (var role in roles)
        {
            claims.Add(new Claim("roles", role));
        }

        var token = new JwtSecurityToken(
            issuer: TestIssuer,
            audience: TestAudience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: TestSigningCredentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
