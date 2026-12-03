using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using AgroLens.Monitoring.Application.Abstractions;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace AgroLens.Monitoring.Api.IntegrationTests;

public sealed class MonitoringApiFactory : WebApplicationFactory<Program>
{
    public const string Issuer = "http://test-issuer";
    public const string Audience = "agrolens-api";

    public static readonly DateTimeOffset ReadingAt = new(2026, 11, 10, 17, 20, 0, TimeSpan.Zero);
    public static readonly DateTimeOffset CapturedAt = new(2026, 11, 10, 17, 23, 0, TimeSpan.Zero);

    private static readonly SymmetricSecurityKey SigningKey = new(Encoding.UTF8.GetBytes(
        "monitoring-test-secret-key-with-at-least-32-characters-for-hs256"));

    public FakeSourceHandler Climate { get; } = new(
        $$"""{"readings":[{"timestamp":"{{ReadingAt:O}}","value":27.4,"sensor":"greenhouse-1"}]}""");

    public FakeSourceHandler Images { get; } = new(
        $$"""{"items":[{"id":"{{Guid.CreateVersion7()}}","capturedAt":"{{CapturedAt:O}}","status":"Completed"}],"totalCount":1}""");

    public static string CreateToken(string scope, params string[] roles)
    {
        var claims = new List<Claim> { new("sub", "test-user"), new("scope", scope) };
        claims.AddRange(roles.Select(r => new Claim("roles", r)));

        var token = new JwtSecurityToken(
            issuer: Issuer,
            audience: Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: new SigningCredentials(SigningKey, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Auth:ValidIssuer", Issuer);
        builder.UseSetting("Auth:Audience", Audience);
        builder.UseSetting("Auth:RequireHttpsMetadata", "false");
        builder.UseEnvironment("Test");

        builder.ConfigureTestServices(services =>
        {
            services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(
                    new OpenIdConnectConfiguration());
                options.TokenValidationParameters.ValidIssuer = Issuer;
                options.TokenValidationParameters.ValidAudience = Audience;
                options.TokenValidationParameters.IssuerSigningKey = SigningKey;
            });

            services.AddHttpClient(nameof(IClimateClient)).ConfigurePrimaryHttpMessageHandler(() => Climate);
            services.AddHttpClient(nameof(IImagesClient)).ConfigurePrimaryHttpMessageHandler(() => Images);

            // Keeps the real retry pipeline but without backoff, so simulated 5xx fail fast.
            foreach (var client in new[] { nameof(IClimateClient), nameof(IImagesClient) })
            {
                services.PostConfigure<HttpStandardResilienceOptions>($"{client}-standard",
                    options => options.Retry.Delay = TimeSpan.Zero);
            }
        });
    }
}
