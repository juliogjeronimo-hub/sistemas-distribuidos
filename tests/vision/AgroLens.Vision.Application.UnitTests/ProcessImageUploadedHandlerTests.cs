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
        Assert.Equal(new[] { (0, 0, 1), (1, 1, 2) }, fixture.Unit.Commits);

        var inboxMessage = Assert.Single(fixture.Inbox.Messages);
        Assert.Equal(command.MessageId, inboxMessage.MessageId);
        Assert.Equal(VisionConsumers.ImageUploaded, inboxMessage.Consumer);

        var outbox = fixture.Outbox.Messages.Single(message => message.Type == nameof(ImageAnalyzedV1));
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
    public async Task HandleAsync_FirstDelivery_PublishesStartedBeforeEngineAndBeforeFinalResult()
    {
        var fixture = new ProcessingFixture();
        fixture.Harness.Detector.Behavior = _ => Task.FromResult(Result.Success<IReadOnlyList<RawDetection>>(
            [new RawDetection("cup", 0.91, 10, 20, 30, 40)]));
        var detectorCallsAtStartedCommit = -1;
        fixture.Unit.Behavior = commitNumber =>
        {
            if (commitNumber == 1)
            {
                detectorCallsAtStartedCommit = fixture.Harness.Detector.Calls;
            }

            return Result.Success();
        };
        var command = ProcessingFixture.Command();

        await fixture.Handler.HandleAsync(command);

        Assert.Equal(0, detectorCallsAtStartedCommit);
        Assert.Equal(2, fixture.Outbox.Messages.Count);
        var started = fixture.Outbox.Messages[0];
        var final = fixture.Outbox.Messages[1];
        Assert.Equal(nameof(ImageProcessingStartedV1), started.Type);
        Assert.Equal(nameof(ImageAnalyzedV1), final.Type);
        Assert.NotEqual(started.MessageId, final.MessageId);
        Assert.Equal(command.MessageId.ToString(), started.CausationId);
        Assert.Equal(command.CorrelationId, started.CorrelationId);
        Assert.Equal("vision", started.Producer);
        var payload = JsonSerializer.Deserialize<ImageProcessingStartedV1>(started.Payload, JsonOptions);
        Assert.NotNull(payload);
        Assert.Equal(command.ImageId, payload.ImageId);
        Assert.Equal(fixture.Harness.Time.GetUtcNow(), payload.StartedAt);
    }

    [Fact]
    public async Task HandleAsync_RetryAttempt_DoesNotPublishStarted()
    {
        var fixture = new ProcessingFixture();
        fixture.Harness.Detector.Behavior = _ => Task.FromResult(Result.Success<IReadOnlyList<RawDetection>>(
            [new RawDetection("cup", 0.91, 10, 20, 30, 40)]));

        var result = await fixture.Handler.HandleAsync(ProcessingFixture.Command(attempt: 1));

        Assert.Equal(AnalysisOutcomeKind.Completed, result.Value.Kind);
        Assert.Equal(new[] { (1, 1, 1) }, fixture.Unit.Commits);
        var outbox = Assert.Single(fixture.Outbox.Messages);
        Assert.Equal(nameof(ImageAnalyzedV1), outbox.Type);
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
        Assert.Equal(
            [nameof(ImageProcessingStartedV1), nameof(ImageAnalyzedV1)],
            fixture.Outbox.Messages.Select(message => message.Type).ToList());
        Assert.Equal(
            [first.MessageId, second.MessageId],
            fixture.Inbox.Messages.Select(message => message.MessageId).ToList());
    }

    [Fact]
    public async Task HandleAsync_UniqueIndexRejectsConcurrentAnalysis_ReturnsImageAlreadyAnalyzed()
    {
        var fixture = new ProcessingFixture();
        fixture.Unit.Behavior = commitNumber => commitNumber == 1
            ? Result.Success()
            : Result.Failure(AnalysisErrors.ImageAlreadyAnalyzed());

        var result = await fixture.Handler.HandleAsync(ProcessingFixture.Command());

        Assert.True(result.IsSuccess);
        Assert.Equal(AnalysisOutcomeKind.ImageAlreadyAnalyzed, result.Value.Kind);
        Assert.Equal(1, fixture.Harness.Detector.Calls);
    }

    [Fact]
    public async Task HandleAsync_TransientFailure_RecordsOnlyStartedSoRedeliveryRunsAgain()
    {
        var fixture = new ProcessingFixture();
        fixture.Harness.Detector.Behavior = _ => Task.FromResult(
            Result.Failure<IReadOnlyList<RawDetection>>(AnalysisErrors.DetectionFailed("session crashed")));

        var result = await fixture.Handler.HandleAsync(ProcessingFixture.Command());

        Assert.Equal(AnalysisOutcomeKind.RetryRequested, result.Value.Kind);
        Assert.Empty(fixture.Analyses.Analyses);
        Assert.Empty(fixture.Inbox.Messages);
        Assert.Equal(nameof(ImageProcessingStartedV1), Assert.Single(fixture.Outbox.Messages).Type);
        Assert.Equal(new[] { (0, 0, 1) }, fixture.Unit.Commits);
    }

    [Fact]
    public async Task HandleAsync_PermanentFailure_RecordsFailureEventWithInbox()
    {
        var fixture = new ProcessingFixture();
        fixture.Harness.Reader.Behavior = () => Result.Failure<Stream>(AnalysisErrors.ImageNotFound("2026/01/photo.jpg"));
        var command = ProcessingFixture.Command();

        var result = await fixture.Handler.HandleAsync(command);

        Assert.Equal(AnalysisOutcomeKind.Failed, result.Value.Kind);
        Assert.Equal(new[] { (0, 0, 1), (1, 1, 2) }, fixture.Unit.Commits);
        Assert.Equal(command.MessageId, Assert.Single(fixture.Inbox.Messages).MessageId);
        var outbox = fixture.Outbox.Messages.Single(message => message.Type == nameof(ImageAnalysisFailedV1));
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
