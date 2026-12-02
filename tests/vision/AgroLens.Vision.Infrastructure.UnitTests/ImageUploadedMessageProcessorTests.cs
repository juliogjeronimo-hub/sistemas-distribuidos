using System.Text.Json;
using AgroLens.BuildingBlocks.Contracts;
using AgroLens.BuildingBlocks.Messaging.RabbitMq;
using AgroLens.Vision.Application;
using AgroLens.Vision.Application.Abstractions;
using AgroLens.Vision.Application.UseCases;
using AgroLens.Vision.Domain.Analyses;
using AgroLens.Vision.Domain.Common;
using AgroLens.Vision.Infrastructure.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using RabbitMQ.Client;
using Xunit;

namespace AgroLens.Vision.Infrastructure.UnitTests;

public sealed class ImageUploadedMessageProcessorTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task ProcessAsync_ValidEnvelopeAndCompletedOutcome_ReturnsAck()
    {
        using var fixture = new ProcessorFixture();
        fixture.Handler.Behavior = _ => Result.Success(AnalysisOutcome.AlreadyProcessed());

        var disposition = await fixture.Processor.ProcessAsync(Body(), Properties(), CancellationToken.None);

        Assert.Equal(MessageDispositionKind.Acked, disposition.Kind);
        var command = Assert.Single(fixture.Handler.Commands);
        Assert.Equal(0, command.Attempt);
        Assert.Equal("correlation-1", command.CorrelationId);
    }

    [Fact]
    public async Task ProcessAsync_MessageIdNotAGuid_ReturnsDeadLetterWithoutRunningHandler()
    {
        using var fixture = new ProcessorFixture();
        var properties = Properties();
        properties.MessageId = "not-a-guid";

        var disposition = await fixture.Processor.ProcessAsync(Body(), properties, CancellationToken.None);

        Assert.Equal(MessageDispositionKind.DeadLettered, disposition.Kind);
        Assert.Empty(fixture.Handler.Commands);
    }

    [Fact]
    public async Task ProcessAsync_MissingCorrelationId_ReturnsDeadLetterWithoutRunningHandler()
    {
        using var fixture = new ProcessorFixture();
        var properties = Properties();
        properties.CorrelationId = null;

        var disposition = await fixture.Processor.ProcessAsync(Body(), properties, CancellationToken.None);

        Assert.Equal(MessageDispositionKind.DeadLettered, disposition.Kind);
        Assert.Empty(fixture.Handler.Commands);
    }

    [Fact]
    public async Task ProcessAsync_UnexpectedEventType_ReturnsDeadLetterWithoutRunningHandler()
    {
        using var fixture = new ProcessorFixture();
        var properties = Properties();
        properties.Type = nameof(ImageAnalyzedV1);

        var disposition = await fixture.Processor.ProcessAsync(Body(), properties, CancellationToken.None);

        Assert.Equal(MessageDispositionKind.DeadLettered, disposition.Kind);
        Assert.Empty(fixture.Handler.Commands);
    }

    [Fact]
    public async Task ProcessAsync_BodyIsNotValidJson_ReturnsDeadLetterWithoutRunningHandler()
    {
        using var fixture = new ProcessorFixture();

        var disposition = await fixture.Processor.ProcessAsync(
            "{ not json"u8.ToArray(),
            Properties(),
            CancellationToken.None);

        Assert.Equal(MessageDispositionKind.DeadLettered, disposition.Kind);
        Assert.Empty(fixture.Handler.Commands);
    }

    [Fact]
    public async Task ProcessAsync_RetryRequestedOnFirstAttempt_ReturnsRetryWithCountOne()
    {
        using var fixture = new ProcessorFixture();
        fixture.Handler.Behavior = _ => Result.Success(
            AnalysisOutcome.RetryRequested(AnalysisFailureStage.Detect, "timeout"));

        var disposition = await fixture.Processor.ProcessAsync(Body(), Properties(), CancellationToken.None);

        Assert.Equal(MessageDispositionKind.Retried, disposition.Kind);
        Assert.Equal(1, disposition.RetryCount);
    }

    [Fact]
    public async Task ProcessAsync_RetryCountHeaderPresent_RunsHandlerWithThatAttempt()
    {
        using var fixture = new ProcessorFixture();
        fixture.Handler.Behavior = _ => Result.Success(
            AnalysisOutcome.RetryRequested(AnalysisFailureStage.Detect, "timeout"));
        var properties = Properties(retryCount: 2);

        var disposition = await fixture.Processor.ProcessAsync(Body(), properties, CancellationToken.None);

        Assert.Equal(2, Assert.Single(fixture.Handler.Commands).Attempt);
        Assert.Equal(MessageDispositionKind.Retried, disposition.Kind);
        Assert.Equal(3, disposition.RetryCount);
    }

    [Fact]
    public async Task ProcessAsync_InfrastructureFailureBeforeLastAttempt_ReturnsRetry()
    {
        using var fixture = new ProcessorFixture();
        fixture.Handler.Behavior = _ => throw new InvalidOperationException("database unavailable");

        var disposition = await fixture.Processor.ProcessAsync(Body(), Properties(), CancellationToken.None);

        Assert.Equal(MessageDispositionKind.Retried, disposition.Kind);
        Assert.Equal(1, disposition.RetryCount);
    }

    [Fact]
    public async Task ProcessAsync_InfrastructureFailureOnLastAttempt_ReturnsDeadLetter()
    {
        using var fixture = new ProcessorFixture();
        fixture.Handler.Behavior = _ => throw new InvalidOperationException("database unavailable");
        var lastAttempt = Properties(retryCount: fixture.Options.MaxRetries);

        var disposition = await fixture.Processor.ProcessAsync(Body(), lastAttempt, CancellationToken.None);

        Assert.Equal(MessageDispositionKind.DeadLettered, disposition.Kind);
    }

    [Fact]
    public async Task ProcessAsync_RetriesExhausted_ReturnsDeadLetter()
    {
        using var fixture = new ProcessorFixture();
        fixture.Handler.Behavior = _ => Result.Success(
            AnalysisOutcome.RetriesExhausted(
                Analysis.Start(Guid.CreateVersion7(), Guid.CreateVersion7(), DateTimeOffset.UnixEpoch).Value,
                AnalysisFailureStage.Detect,
                "timeout"));

        var disposition = await fixture.Processor.ProcessAsync(Body(), Properties(retryCount: 3), CancellationToken.None);

        Assert.Equal(MessageDispositionKind.DeadLettered, disposition.Kind);
    }

    [Fact]
    public async Task ProcessAsync_HandlerReturnsFailure_ReturnsDeadLetter()
    {
        using var fixture = new ProcessorFixture();
        fixture.Handler.Behavior = _ => Result.Failure<AnalysisOutcome>(
            Error.Validation("StorageKey", "StorageKey is required."));

        var disposition = await fixture.Processor.ProcessAsync(Body(), Properties(), CancellationToken.None);

        Assert.Equal(MessageDispositionKind.DeadLettered, disposition.Kind);
    }

    private static ReadOnlyMemory<byte> Body() =>
        JsonSerializer.SerializeToUtf8Bytes(
            new ImageUploadedV1(
                Guid.Parse("0196d0a4-7f3e-7c2a-9b1d-2e4f6a8b0c12"),
                "2026/01/photo.jpg",
                "image/jpeg",
                DateTimeOffset.Parse("2026-01-01T10:00:00Z", System.Globalization.CultureInfo.InvariantCulture),
                "sha256"),
            JsonOptions);

    private static BasicProperties Properties(int? retryCount = null)
    {
        var properties = RabbitMqEnvelope.ToBasicProperties(new EventEnvelope
        {
            MessageId = Guid.Parse("0196d0a4-7f3e-7c2a-9b1d-2e4f6a8b0c99"),
            OccurredAt = DateTimeOffset.Parse("2026-01-01T10:00:00Z", System.Globalization.CultureInfo.InvariantCulture),
            CorrelationId = "correlation-1",
            CausationId = null,
            Type = nameof(ImageUploadedV1),
            Version = 1,
            Producer = "images",
        });

        if (retryCount is int count)
        {
            properties.Headers![ImageUploadedTopology.RetryCountHeader] = count;
        }

        return properties;
    }

    private sealed class FakeAnalysisHandler : ICommandHandler<ProcessImageUploadedCommand, AnalysisOutcome>
    {
        public Func<ProcessImageUploadedCommand, Result<AnalysisOutcome>> Behavior { get; set; } =
            _ => Result.Success(AnalysisOutcome.AlreadyProcessed());

        public List<ProcessImageUploadedCommand> Commands { get; } = [];

        public Task<Result<AnalysisOutcome>> HandleAsync(ProcessImageUploadedCommand command, CancellationToken ct = default)
        {
            Commands.Add(command);
            return Task.FromResult(Behavior(command));
        }
    }

    private sealed class ProcessorFixture : IDisposable
    {
        private readonly ServiceProvider provider;

        public ProcessorFixture()
        {
            Handler = new FakeAnalysisHandler();
            Options = new VisionOptions();

            var services = new ServiceCollection();
            services.AddSingleton<ICommandHandler<ProcessImageUploadedCommand, AnalysisOutcome>>(Handler);
            provider = services.BuildServiceProvider();

            Processor = new ImageUploadedMessageProcessor(
                provider.GetRequiredService<IServiceScopeFactory>(),
                Options,
                NullLogger<ImageUploadedMessageProcessor>.Instance);
        }

        public FakeAnalysisHandler Handler { get; }

        public VisionOptions Options { get; }

        public ImageUploadedMessageProcessor Processor { get; }

        public void Dispose() => provider.Dispose();
    }
}
