using System.Text.Json;
using AgroLens.BuildingBlocks.Contracts;
using AgroLens.BuildingBlocks.Messaging.Inbox;
using AgroLens.Vision.Application.Ports;
using AgroLens.Vision.Application.UseCases;
using AgroLens.Vision.Domain.Analyses;
using AgroLens.Vision.Domain.Common;
using Xunit;

namespace AgroLens.Vision.Application.UnitTests;

public sealed class ProcessImageUploadedHandlerTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task HandleAsync_TargetDetected_CommitsAnalysisInboxAndOutboxInOneTransaction()
    {
        var fixture = new ProcessingFixture();
        fixture.Harness.Detector.Behavior = _ => Task.FromResult(Result.Success<IReadOnlyList<RawDetection>>(
            [new RawDetection("cup", 0.91, 10, 20, 30, 40)]));
        fixture.Harness.Recognizer.Behavior = () => Result.Success(new TextRecognition("LOTE 42", "por+eng", 35));
        var command = ProcessingFixture.Command();

        var result = await fixture.Handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Equal(AnalysisOutcomeKind.Completed, result.Value.Kind);
        var analysis = Assert.Single(fixture.Analyses.Analyses);
        Assert.Equal(analysis.Id, result.Value.AnalysisId);
        Assert.Equal((1, 1, 1), Assert.Single(fixture.Unit.Commits));

        var inboxMessage = Assert.Single(fixture.Inbox.Messages);
        Assert.Equal(command.MessageId, inboxMessage.MessageId);
        Assert.Equal(VisionConsumers.ImageUploaded, inboxMessage.Consumer);

        var outbox = Assert.Single(fixture.Outbox.Messages);
        Assert.Equal(nameof(ImageAnalyzedV1), outbox.Type);
        Assert.Equal(command.MessageId.ToString(), outbox.CausationId);
        Assert.Equal(command.CorrelationId, outbox.CorrelationId);
        var payload = JsonSerializer.Deserialize<ImageAnalyzedV1>(outbox.Payload, JsonOptions);
        Assert.NotNull(payload);
        Assert.Equal(analysis.Id, payload.AnalysisId);
        Assert.Equal(command.ImageId, payload.ImageId);
        Assert.Equal("LOTE 42", payload.OcrText);
        Assert.Equal("cup", Assert.Single(payload.Detections).ClassName);
    }

    [Fact]
    public async Task HandleAsync_MessageAlreadyInInbox_SkipsEngineAndWrites()
    {
        var fixture = new ProcessingFixture();
        var command = ProcessingFixture.Command();
        fixture.Inbox.Messages.Add(new InboxMessage
        {
            MessageId = command.MessageId,
            Consumer = VisionConsumers.ImageUploaded,
            ProcessedAt = fixture.Harness.Time.GetUtcNow(),
        });

        var result = await fixture.Handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Equal(AnalysisOutcomeKind.AlreadyProcessed, result.Value.Kind);
        Assert.Equal(0, fixture.Harness.Detector.Calls);
        Assert.Empty(fixture.Analyses.Analyses);
        Assert.Empty(fixture.Outbox.Messages);
        Assert.Empty(fixture.Unit.Commits);
    }

    [Fact]
    public async Task HandleAsync_SecondMessageIdForSameImage_DoesNotDuplicateAnalysis()
    {
        var fixture = new ProcessingFixture();
        fixture.Harness.Detector.Behavior = _ => Task.FromResult(Result.Success<IReadOnlyList<RawDetection>>(
            [new RawDetection("cup", 0.91, 10, 20, 30, 40)]));
        var imageId = Guid.CreateVersion7();
        var first = ProcessingFixture.Command(imageId: imageId);
        var second = ProcessingFixture.Command(imageId: imageId);

        var firstResult = await fixture.Handler.HandleAsync(first);
        var secondResult = await fixture.Handler.HandleAsync(second);

        Assert.Equal(AnalysisOutcomeKind.Completed, firstResult.Value.Kind);
        Assert.Equal(AnalysisOutcomeKind.ImageAlreadyAnalyzed, secondResult.Value.Kind);
        Assert.Equal(1, fixture.Harness.Detector.Calls);
        Assert.Single(fixture.Analyses.Analyses);
        Assert.Single(fixture.Outbox.Messages);
        Assert.Equal(
            [first.MessageId, second.MessageId],
            fixture.Inbox.Messages.Select(message => message.MessageId).ToList());
    }

    [Fact]
    public async Task HandleAsync_UniqueIndexRejectsConcurrentAnalysis_ReturnsImageAlreadyAnalyzed()
    {
        var fixture = new ProcessingFixture();
        fixture.Unit.Behavior = () => Result.Failure(AnalysisErrors.ImageAlreadyAnalyzed());

        var result = await fixture.Handler.HandleAsync(ProcessingFixture.Command());

        Assert.True(result.IsSuccess);
        Assert.Equal(AnalysisOutcomeKind.ImageAlreadyAnalyzed, result.Value.Kind);
        Assert.Equal(1, fixture.Harness.Detector.Calls);
    }

    [Fact]
    public async Task HandleAsync_TransientFailure_RecordsNothingSoRedeliveryRunsAgain()
    {
        var fixture = new ProcessingFixture();
        fixture.Harness.Detector.Behavior = _ => Task.FromResult(
            Result.Failure<IReadOnlyList<RawDetection>>(AnalysisErrors.DetectionFailed("session crashed")));

        var result = await fixture.Handler.HandleAsync(ProcessingFixture.Command());

        Assert.Equal(AnalysisOutcomeKind.RetryRequested, result.Value.Kind);
        Assert.Empty(fixture.Analyses.Analyses);
        Assert.Empty(fixture.Inbox.Messages);
        Assert.Empty(fixture.Outbox.Messages);
        Assert.Empty(fixture.Unit.Commits);
    }

    [Fact]
    public async Task HandleAsync_PermanentFailure_RecordsFailureEventWithInbox()
    {
        var fixture = new ProcessingFixture();
        fixture.Harness.Reader.Behavior = () => Result.Failure<Stream>(AnalysisErrors.ImageNotFound("2026/01/photo.jpg"));
        var command = ProcessingFixture.Command();

        var result = await fixture.Handler.HandleAsync(command);

        Assert.Equal(AnalysisOutcomeKind.Failed, result.Value.Kind);
        Assert.Equal((1, 1, 1), Assert.Single(fixture.Unit.Commits));
        Assert.Equal(command.MessageId, Assert.Single(fixture.Inbox.Messages).MessageId);
        var outbox = Assert.Single(fixture.Outbox.Messages);
        Assert.Equal(nameof(ImageAnalysisFailedV1), outbox.Type);
        var payload = JsonSerializer.Deserialize<ImageAnalysisFailedV1>(outbox.Payload, JsonOptions);
        Assert.NotNull(payload);
        Assert.Equal(nameof(AnalysisFailureStage.Load), payload.Stage);
        Assert.Equal(command.ImageId, payload.ImageId);
    }

    private sealed class ProcessingFixture
    {
        public AnalysisHarness Harness { get; } = new();

        public InMemoryAnalysisRepository Analyses { get; } = new();

        public InMemoryInboxStore Inbox { get; } = new();

        public InMemoryOutbox Outbox { get; } = new();

        public RecordingUnitOfWork Unit { get; }

        public ProcessImageUploadedHandler Handler { get; }

        public ProcessingFixture()
        {
            Unit = new RecordingUnitOfWork(Analyses, Inbox, Outbox);
            var recorder = new AnalysisResultRecorder(Analyses, Inbox, Outbox, Unit, Harness.Time);
            Handler = new ProcessImageUploadedHandler(Harness.Handler, Analyses, Inbox, recorder);
        }

        public static ProcessImageUploadedCommand Command(Guid? messageId = null, Guid? imageId = null, int attempt = 0) =>
            new(
                messageId ?? Guid.CreateVersion7(),
                imageId ?? Guid.CreateVersion7(),
                "2026/01/photo.jpg",
                "correlation-1",
                attempt);
    }
}
