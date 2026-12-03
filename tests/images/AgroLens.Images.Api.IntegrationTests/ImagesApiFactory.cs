using System.Globalization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using AgroLens.Images.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;
using Xunit;

namespace AgroLens.Images.Api.IntegrationTests;

/// <summary>
/// Spins up a real PostgreSQL container before the test session and tears it down
/// after. The container's connection string overrides whatever is in
/// appsettings.json so the API always connects to the ephemeral test database.
/// </summary>
public sealed class ImagesApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .WithDatabase("images_test")
        .WithUsername("images")
        .WithPassword("images_test_pw")
        .Build();

    private const string RabbitUser = "agrolens";
    private const string RabbitPassword = "agrolens_test_pw";

    private readonly RabbitMqContainer _rabbit = new RabbitMqBuilder()
        .WithImage("rabbitmq:3.13-management-alpine")
        .WithUsername(RabbitUser)
        .WithPassword(RabbitPassword)
        .Build();

    /// <summary>
    /// Returns the connection string for the running container.
    /// Exposed so tests that stop the container can rebuild a client afterwards.
    /// </summary>
    public string ConnectionString => _postgres.GetConnectionString();

    // ── IAsyncLifetime ────────────────────────────────────────────────────────

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _rabbit.StartAsync());
        await MigrateDatabaseAsync();
    }

    public new async Task DisposeAsync()
    {
        await _postgres.DisposeAsync();
        await base.DisposeAsync();
        await _rabbit.DisposeAsync();
    }

    // Runs before the host starts: touching Services starts the hosted services, and
    // OutboxPublisher queries outbox_messages as soon as it runs.
    private async Task MigrateDatabaseAsync()
    {
        var options = new DbContextOptionsBuilder<ImagesDbContext>()
            .UseNpgsql(_postgres.GetConnectionString())
            .Options;

        await using var context = new ImagesDbContext(options);
        await context.Database.MigrateAsync();
    }

    // ── Helpers for failure-injection tests ───────────────────────────────────

    /// <summary>
    /// Stops the PostgreSQL container to simulate a dependency failure.
    /// Used by tests that verify /health/ready returns 503 when the DB is down.
    /// </summary>
    public Task StopPostgresAsync() => _postgres.StopAsync();

    /// <summary>
    /// Restarts the PostgreSQL container after a failure-injection test so
    /// subsequent tests in the same session start from a clean state.
    /// </summary>
    public Task RestartPostgresAsync() => _postgres.StartAsync();

    // ── WebApplicationFactory ─────────────────────────────────────────────────

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // UseSetting is visible while Program reads configuration eagerly;
        // ConfigureAppConfiguration would only apply after AddInfrastructure ran.
        builder.UseSetting("ConnectionStrings:Images", _postgres.GetConnectionString());
        builder.UseSetting("RabbitMq:Host", _rabbit.Hostname);
        builder.UseSetting("RabbitMq:Port", _rabbit.GetMappedPublicPort(5672).ToString(CultureInfo.InvariantCulture));
        builder.UseSetting("RabbitMq:Username", RabbitUser);
        builder.UseSetting("RabbitMq:Password", RabbitPassword);

        // Use the Test environment so the app doesn't try to talk to any
        // real infrastructure that isn't present in CI.
        builder.UseEnvironment("Test");
    }
}
