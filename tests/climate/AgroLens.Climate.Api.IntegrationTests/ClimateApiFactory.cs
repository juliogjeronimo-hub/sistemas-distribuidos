using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Testcontainers.InfluxDb;
using Xunit;

namespace AgroLens.Climate.Api.IntegrationTests;

public sealed class ClimateApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string Org = "agrolens-test";
    public const string Bucket = "temperatures";
    public const string AdminToken = "climate-test-token";
    public const string Issuer = "http://test-issuer";
    public const string Audience = "agrolens-api";

    public static readonly DateTimeOffset SeriesStart = new(2025, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly SymmetricSecurityKey SigningKey = new(Encoding.UTF8.GetBytes(
        "climate-test-secret-key-with-at-least-32-characters-for-hs256"));

    private readonly InfluxDbContainer _influx = new InfluxDbBuilder()
        .WithImage("influxdb:2.7")
        .WithOrganization(Org)
        .WithBucket(Bucket)
        .WithAdminToken(AdminToken)
        .Build();

    public async Task InitializeAsync()
    {
        await _influx.StartAsync();
        await SeedAsync();
    }

    public new async Task DisposeAsync()
    {
        await _influx.DisposeAsync();
        await base.DisposeAsync();
    }

    public static string CreateToken(string scope, params string[] roles)
    {
        var claims = new List<System.Security.Claims.Claim>
        {
            new("sub", "test-user"),
            new("scope", scope),
        };
        claims.AddRange(roles.Select(r => new System.Security.Claims.Claim("roles", r)));

        var token = new System.IdentityModel.Tokens.Jwt.JwtSecurityToken(
            issuer: Issuer,
            audience: Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: new SigningCredentials(SigningKey, SecurityAlgorithms.HmacSha256));
        return new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().WriteToken(token);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Auth:ValidIssuer", Issuer);
        builder.UseSetting("Auth:Audience", Audience);
        builder.UseSetting("Auth:RequireHttpsMetadata", "false");
        builder.UseSetting("Influx:Url", _influx.GetAddress());
        builder.UseSetting("Influx:Org", Org);
        builder.UseSetting("Influx:Bucket", Bucket);
        builder.UseSetting("Influx:Measurement", "temperature");
        builder.UseSetting("Influx:Token", AdminToken);
        builder.UseEnvironment("Test");

        builder.ConfigureTestServices(services =>
            services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(
                    new OpenIdConnectConfiguration());
                options.TokenValidationParameters.ValidIssuer = Issuer;
                options.TokenValidationParameters.ValidAudience = Audience;
                options.TokenValidationParameters.IssuerSigningKey = SigningKey;
            }));
    }

    private async Task SeedAsync()
    {
        var lines = new StringBuilder();
        for (var i = 0; i < 3; i++)
        {
            var seconds = SeriesStart.AddMinutes(10 * i).ToUnixTimeSeconds();
            lines.Append(CultureInfo.InvariantCulture, $"temperature,sensor=s1 value={20 + i}.5 {seconds}\n");
        }

        using var http = new HttpClient { BaseAddress = new Uri(_influx.GetAddress()) };
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Token", AdminToken);
        using var response = await http.PostAsync(
            $"api/v2/write?org={Org}&bucket={Bucket}&precision=s",
            new StringContent(lines.ToString(), Encoding.UTF8, "text/plain"));
        response.EnsureSuccessStatusCode();
    }
}
