using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using AgroLens.Images.Infrastructure.Data;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;
using Xunit;

namespace AgroLens.Images.Api.IntegrationTests;

public sealed class UploadPipelineFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const string Issuer = "https://keycloak.test/realms/agrolens";
    private const string Audience = "agrolens-api";
    private const string SigningKey = "upload-pipeline-signing-key-with-at-least-32-characters";
    private const string RabbitUser = "agrolens";
    private const string RabbitPassword = "agrolens_test_pw";

    private readonly PostgreSqlContainer postgres = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .WithDatabase("images_upload_test")
        .WithUsername("images")
        .WithPassword("images_test_pw")
        .Build();

    private readonly RabbitMqContainer rabbit = new RabbitMqBuilder()
        .WithImage("rabbitmq:3.13-management-alpine")
        .WithUsername(RabbitUser)
        .WithPassword(RabbitPassword)
        .Build();

    private readonly string storagePath = Path.Combine(Path.GetTempPath(), $"agrolens-images-{Guid.NewGuid():N}");

    public string PostgresConnectionString => postgres.GetConnectionString();

    public Uri RabbitUri => new(rabbit.GetConnectionString());

    public string StoragePath => storagePath;

    public async Task InitializeAsync()
    {
        await Task.WhenAll(postgres.StartAsync(), rabbit.StartAsync());

        var options = new DbContextOptionsBuilder<ImagesDbContext>()
            .UseNpgsql(postgres.GetConnectionString())
            .Options;

        await using var context = new ImagesDbContext(options);
        await context.Database.MigrateAsync();
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await Task.WhenAll(postgres.DisposeAsync().AsTask(), rabbit.DisposeAsync().AsTask());

        if (Directory.Exists(storagePath))
        {
            Directory.Delete(storagePath, recursive: true);
        }
    }

    public static string CreateToken(string subject, string scopes, string role)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningKey));
        var token = new JwtSecurityToken(
            issuer: Issuer,
            audience: Audience,
            claims:
            [
                new Claim("sub", subject),
                new Claim("scope", scopes),
                new Claim("roles", role),
            ],
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Test");
        builder.UseSetting("ConnectionStrings:Images", postgres.GetConnectionString());
        builder.UseSetting("RabbitMq:Host", rabbit.Hostname);
        builder.UseSetting("RabbitMq:Port", rabbit.GetMappedPublicPort(5672).ToString(System.Globalization.CultureInfo.InvariantCulture));
        builder.UseSetting("RabbitMq:Username", RabbitUser);
        builder.UseSetting("RabbitMq:Password", RabbitPassword);
        builder.UseSetting("Images:StoragePath", storagePath);
        builder.UseSetting("Auth:ValidIssuer", Issuer);
        builder.UseSetting("Auth:Audience", Audience);

        builder.ConfigureTestServices(services =>
        {
            services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                options.Authority = null;
                options.MetadataAddress = null!;
                options.Configuration = new OpenIdConnectConfiguration();
                options.TokenValidationParameters.ValidIssuer = Issuer;
                options.TokenValidationParameters.ValidAudience = Audience;
                options.TokenValidationParameters.IssuerSigningKey =
                    new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningKey));
            });
        });
    }
}
