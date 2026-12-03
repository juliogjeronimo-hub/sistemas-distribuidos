using AgroLens.BuildingBlocks.Contracts;
using AgroLens.Images.Application.Abstractions;
using AgroLens.Images.Application.EventHandlers;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using AgroLens.Images.Domain.Images;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace AgroLens.Images.Api.IntegrationTests;

public sealed class ResultProjectionTests(UploadPipelineFactory factory) : IClassFixture<UploadPipelineFactory>
{
    private const string Sha256 = "abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789";
    private static readonly DateTimeOffset Now = new(2025, 1, 10, 12, 0, 0, TimeSpan.Zero);

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    [Fact]
    public async Task Analyzed_WithTwoCupsAndOcr_CompletesImageAndStoresBothDetections()
    {
        var imageId = await SeedPendingImageAsync();

        await HandleAnalyzedAsync(Guid.CreateVersion7(), imageId, [Cup(0.95), Cup(0.81)], ocrText: "LABEL 500ml");

        var (status, _) = await ReadImageAsync(imageId);
        Assert.Equal("Completed", status);
        Assert.Equal(2, await CountAsync("SELECT count(*) FROM image_detections WHERE image_id = @id", imageId));
        Assert.Equal(2, await CountAsync("SELECT count(*) FROM image_detections WHERE image_id = @id AND class_name = 'cup'", imageId));
        Assert.Equal(1, await CountAsync("SELECT count(*) FROM image_ocr_results WHERE image_id = @id AND text = 'LABEL 500ml'", imageId));
    }

    [Fact]
    public async Task Analyzed_WithoutOcrText_CompletesImageWithoutOcrRow()
    {
        var imageId = await SeedPendingImageAsync();

        await HandleAnalyzedAsync(Guid.CreateVersion7(), imageId, [], ocrText: string.Empty);

        var (status, _) = await ReadImageAsync(imageId);
        Assert.Equal("Completed", status);
        Assert.Equal(0, await CountAsync("SELECT count(*) FROM image_ocr_results WHERE image_id = @id", imageId));
    }

    [Fact]
    public async Task Failed_WithPendingImage_MarksImageFailedWithStageAndReason()
    {
        var imageId = await SeedPendingImageAsync();

        await HandleFailedAsync(Guid.CreateVersion7(), imageId, stage: "Decode", reason: "corrupt file");

        var (status, error) = await ReadImageAsync(imageId);
        Assert.Equal("Failed", status);
        Assert.Equal("Decode: corrupt file", error);
    }

    [Fact]
    public async Task Analyzed_RedeliveredWithSameMessageId_DoesNotDuplicateResults()
    {
        var imageId = await SeedPendingImageAsync();
        var messageId = Guid.CreateVersion7();

        await HandleAnalyzedAsync(messageId, imageId, [Cup(0.95), Cup(0.81)], ocrText: "LABEL");
        await HandleAnalyzedAsync(messageId, imageId, [Cup(0.95), Cup(0.81)], ocrText: "LABEL");

        Assert.Equal(2, await CountAsync("SELECT count(*) FROM image_detections WHERE image_id = @id", imageId));
        Assert.Equal(1, await CountAsync("SELECT count(*) FROM image_ocr_results WHERE image_id = @id", imageId));
        Assert.Equal(1, await CountAsync("SELECT count(*) FROM inbox_messages WHERE message_id = @id AND consumer = 'images.image-analyzed-v1'", messageId));
    }

    [Fact]
    public async Task Analyzed_ForUnknownImage_ReturnsWithoutException()
    {
        var imageId = Guid.CreateVersion7();

        await HandleAnalyzedAsync(Guid.CreateVersion7(), imageId, [Cup(0.95)], ocrText: "LABEL");
        await HandleFailedAsync(Guid.CreateVersion7(), imageId, stage: "Detect", reason: "timeout");

        Assert.Equal(0, await CountAsync("SELECT count(*) FROM image_detections WHERE image_id = @id", imageId));
    }

    [Fact]
    public async Task GetById_AfterAnalyzed_ReturnsDetectionsWithBoundingBoxAndOcr()
    {
        var imageId = await SeedPendingImageAsync();
        await HandleAnalyzedAsync(Guid.CreateVersion7(), imageId, [Cup(0.95), Cup(0.81)], ocrText: "LABEL 500ml");

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            UploadPipelineFactory.CreateToken("alice", "images.read", "viewer"));

        using var response = await client.GetAsync($"/v1/images/{imageId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = json.RootElement;
        Assert.Equal("Completed", root.GetProperty("status").GetString());

        var detections = root.GetProperty("detections");
        Assert.Equal(2, detections.GetArrayLength());
        Assert.Equal("cup", detections[0].GetProperty("className").GetString());
        Assert.Equal(0.95, detections[0].GetProperty("confidence").GetDouble());
        Assert.Equal(10, detections[0].GetProperty("x").GetDouble());
        Assert.Equal(20, detections[0].GetProperty("y").GetDouble());
        Assert.Equal(100, detections[0].GetProperty("width").GetDouble());
        Assert.Equal(150, detections[0].GetProperty("height").GetDouble());
        Assert.Equal(0.81, detections[1].GetProperty("confidence").GetDouble());

        Assert.Equal("LABEL 500ml", root.GetProperty("ocr").GetProperty("text").GetString());
    }

    private static ImageAnalyzedV1.Detection Cup(double confidence) =>
        new("cup", confidence, 10, 20, 100, 150);

    private async Task<Guid> SeedPendingImageAsync()
    {
        var registered = Image.Register(
            Guid.CreateVersion7(),
            $"{Guid.CreateVersion7():N}.jpg",
            "image/jpeg",
            1024,
            Sha256,
            Now.AddHours(-1),
            CapturedAtSource.Client,
            "bob",
            new FixedTimeProvider(Now));
        Assert.True(registered.IsSuccess);

        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IImageRepository>()
            .AddAsync(registered.Value, CancellationToken.None);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>()
            .CommitAsync(CancellationToken.None);

        return registered.Value.Id;
    }

    private async Task HandleAnalyzedAsync(
        Guid messageId,
        Guid imageId,
        IReadOnlyList<ImageAnalyzedV1.Detection> detections,
        string ocrText)
    {
        var @event = new ImageAnalyzedV1(
            imageId,
            Guid.CreateVersion7(),
            detections,
            ocrText,
            OcrLanguages: "eng",
            ModelName: "yolo",
            ModelVersion: "v8",
            DetectDurationMs: 10,
            OcrDurationMs: 20,
            CompletedAt: Now);

        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ImageAnalyzedHandler>()
            .HandleAsync(Envelope(messageId, nameof(ImageAnalyzedV1)), @event, CancellationToken.None);
    }

    private async Task HandleFailedAsync(Guid messageId, Guid imageId, string stage, string reason)
    {
        var @event = new ImageAnalysisFailedV1(imageId, stage, reason, Now);

        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ImageAnalysisFailedHandler>()
            .HandleAsync(Envelope(messageId, nameof(ImageAnalysisFailedV1)), @event, CancellationToken.None);
    }

    private static EventEnvelope Envelope(Guid messageId, string type) => new()
    {
        MessageId = messageId,
        OccurredAt = Now,
        CorrelationId = Guid.CreateVersion7().ToString("N"),
        Type = type,
        Version = 1,
        Producer = "vision",
    };

    private async Task<(string Status, string? Error)> ReadImageAsync(Guid imageId)
    {
        await using var connection = new NpgsqlConnection(factory.PostgresConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT status, processing_error FROM images WHERE id = @id", connection);
        command.Parameters.AddWithValue("id", imageId);
        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        return (reader.GetString(0), reader.IsDBNull(1) ? null : reader.GetString(1));
    }

    private async Task<long> CountAsync(string sql, Guid id)
    {
        await using var connection = new NpgsqlConnection(factory.PostgresConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", id);
        return (long)(await command.ExecuteScalarAsync())!;
    }
}
