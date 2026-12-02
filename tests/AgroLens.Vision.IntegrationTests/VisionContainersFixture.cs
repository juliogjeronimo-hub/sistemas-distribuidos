using AgroLens.BuildingBlocks.Messaging.RabbitMq;
using Npgsql;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;
using Xunit;

namespace AgroLens.Vision.IntegrationTests;

public sealed class VisionContainersFixture : IAsyncLifetime
{
    private const string RabbitUser = "agrolens";
    private const string RabbitPassword = "agrolens_test_pw";

    private readonly PostgreSqlContainer postgres = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .Build();

    private readonly RabbitMqContainer rabbit = new RabbitMqBuilder()
        .WithImage("rabbitmq:3.13-management-alpine")
        .WithUsername(RabbitUser)
        .WithPassword(RabbitPassword)
        .Build();

    public async Task InitializeAsync() =>
        await Task.WhenAll(postgres.StartAsync(), rabbit.StartAsync());

    public async Task DisposeAsync() =>
        await Task.WhenAll(postgres.DisposeAsync().AsTask(), rabbit.DisposeAsync().AsTask());

    internal async Task<string> CreateDatabaseAsync()
    {
        var name = $"vision_{Guid.NewGuid():N}";

        await using var connection = new NpgsqlConnection(postgres.GetConnectionString());
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
#pragma warning disable CA2100 // The database name is generated from a Guid, never from external input.
        command.CommandText = $"CREATE DATABASE \"{name}\"";
#pragma warning restore CA2100
        await command.ExecuteNonQueryAsync();

        return new NpgsqlConnectionStringBuilder(postgres.GetConnectionString()) { Database = name }.ConnectionString;
    }

    internal async Task<RabbitMqOptions> CreateVirtualHostAsync()
    {
        var virtualHost = $"vision-{Guid.NewGuid():N}";

        await RunCtlAsync("add_vhost", virtualHost);
        await RunCtlAsync("set_permissions", "-p", virtualHost, RabbitUser, ".*", ".*", ".*");

        return new RabbitMqOptions
        {
            Host = rabbit.Hostname,
            Port = rabbit.GetMappedPublicPort(5672),
            VirtualHost = virtualHost,
            Username = RabbitUser,
            Password = RabbitPassword,
            ClientName = "vision-integration-tests",
        };
    }

    private async Task RunCtlAsync(params string[] arguments)
    {
        var result = await rabbit.ExecAsync(["rabbitmqctl", .. arguments]);
        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException($"rabbitmqctl {arguments[0]} failed: {result.Stderr}");
        }
    }
}

[CollectionDefinition(Name)]
public sealed class VisionContainersGroup : ICollectionFixture<VisionContainersFixture>
{
    public const string Name = "Vision containers";
}
