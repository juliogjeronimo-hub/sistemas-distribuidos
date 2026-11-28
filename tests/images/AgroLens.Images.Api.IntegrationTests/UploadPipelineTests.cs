using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using AgroLens.BuildingBlocks.Messaging.RabbitMq;
using Npgsql;
using RabbitMQ.Client;
using Xunit;

namespace AgroLens.Images.Api.IntegrationTests;

public sealed class UploadPipelineTests(UploadPipelineFactory factory) : IClassFixture<UploadPipelineFactory>
{
    private const string TestQueue = "vision.image-uploaded.v1";
    private const string RoutingKey = "images.image-uploaded.v1";

    private static readonly byte[] JpegBytes = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0xFF, 0xD9];

    [Fact]
    public async Task Upload_WithUploaderToken_PersistsRowAndPublishesMessage()
    {
        // Arrange
        await using var connection = await OpenRabbitAsync();
        await using var channel = await connection.CreateChannelAsync();
        await RabbitMqTopology.DeclareConsumerQueueAsync(channel, TestQueue, RoutingKey, CancellationToken.None);
        await channel.QueuePurgeAsync(TestQueue);

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = Bearer("bob", "images.read images.write", "uploader");

        // Act
        var response = await client.PostAsync("/v1/images", BuildForm("2024-05-10T12:00:00-03:00"));

        // Assert
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var imageId = body.RootElement.GetProperty("id").GetGuid();

        Assert.Equal(1, await CountAsync("SELECT count(*) FROM images WHERE id = @id", imageId));
        Assert.Equal(1, await CountAsync("SELECT count(*) FROM outbox_messages WHERE payload ->> 'ImageId' = @id::text", imageId));

        var message = await WaitForMessageAsync(channel);
        Assert.NotNull(message);
        using var payload = JsonDocument.Parse(message.Body.ToArray());
        Assert.Equal(imageId, payload.RootElement.GetProperty("imageId").GetGuid());
        Assert.Equal("ImageUploadedV1", message.BasicProperties.Type);
    }

    [Fact]
    public async Task Upload_WithViewerToken_Returns403()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = Bearer("alice", "images.read", "viewer");

        var response = await client.PostAsync("/v1/images", BuildForm("2024-05-10T12:00:00-03:00"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Upload_WithoutToken_Returns401()
    {
        var client = factory.CreateClient();

        var response = await client.PostAsync("/v1/images", BuildForm("2024-05-10T12:00:00-03:00"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Upload_WithUploaderTokenAndNoCapturedAt_Returns400()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = Bearer("bob", "images.read images.write", "uploader");

        var response = await client.PostAsync("/v1/images", BuildForm(capturedAt: null));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Upload_WithTextFile_Returns400()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = Bearer("bob", "images.read images.write", "uploader");
        using var form = new MultipartFormDataContent
        {
            { new ByteArrayContent("not an image"u8.ToArray()), "file", "note.txt" },
            { new StringContent("2024-05-10T12:00:00-03:00"), "capturedAt" },
        };

        var response = await client.PostAsync("/v1/images", form);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static MultipartFormDataContent BuildForm(string? capturedAt)
    {
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(JpegBytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        form.Add(file, "file", "photo.jpg");
        if (capturedAt is not null)
        {
            form.Add(new StringContent(capturedAt), "capturedAt");
        }

        return form;
    }

    private static AuthenticationHeaderValue Bearer(string subject, string scopes, string role) =>
        new("Bearer", UploadPipelineFactory.CreateToken(subject, scopes, role));

    private Task<IConnection> OpenRabbitAsync() =>
        new ConnectionFactory { Uri = factory.RabbitUri }.CreateConnectionAsync();

    private async Task<long> CountAsync(string sql, Guid id)
    {
        await using var connection = new NpgsqlConnection(factory.PostgresConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", id);
        return (long)(await command.ExecuteScalarAsync())!;
    }

    private static async Task<BasicGetResult?> WaitForMessageAsync(IChannel channel)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (!timeout.IsCancellationRequested)
        {
            var result = await channel.BasicGetAsync(TestQueue, autoAck: true);
            if (result is not null)
            {
                return result;
            }

            await Task.Delay(250, CancellationToken.None);
        }

        return null;
    }
}
