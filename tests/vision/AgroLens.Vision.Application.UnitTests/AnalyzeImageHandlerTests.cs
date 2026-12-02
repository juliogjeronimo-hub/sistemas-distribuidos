using AgroLens.BuildingBlocks.Messaging.Inbox;
using AgroLens.BuildingBlocks.Messaging.Outbox;
using AgroLens.Vision.Application.Ports;
using AgroLens.Vision.Application.UseCases;
using AgroLens.Vision.Domain.Analyses;
using AgroLens.Vision.Domain.Common;
using Xunit;

namespace AgroLens.Vision.Application.UnitTests;

public sealed class AnalyzeImageHandlerTests
{
    [Fact]
    public async Task HandleAsync_TargetDetected_CompletesAndRunsOcr()
    {
        var harness = new AnalysisHarness();
        harness.Detector.Behavior = _ => Task.FromResult(Result.Success<IReadOnlyList<RawDetection>>(
            [new RawDetection("cup", 0.91, 10, 20, 30, 40)]));
        harness.Recognizer.Behavior = () => Result.Success(new TextRecognition("LOTE 42", "por+eng", 35));

        var result = await harness.Handler.HandleAsync(AnalysisHarness.Command());

        Assert.True(result.IsSuccess);
        Assert.Equal(AnalysisOutcomeKind.Completed, result.Value.Kind);
        Assert.NotNull(result.Value.AnalysisId);
        Assert.Equal(1, harness.Detector.Calls);
        Assert.Equal(1, harness.Recognizer.Calls);
    }

    [Fact]
    public async Task HandleAsync_NoDetectionPassesFilter_CompletesWithoutRunningOcr()
    {
        var harness = new AnalysisHarness();
        harness.Detector.Behavior = _ => Task.FromResult(Result.Success<IReadOnlyList<RawDetection>>(
        [
            new RawDetection("person", 0.99, 0, 0, 200, 300),
            new RawDetection("cup", 0.10, 5, 5, 8, 8),
        ]));

        var result = await harness.Handler.HandleAsync(AnalysisHarness.Command());

        Assert.True(result.IsSuccess);
        Assert.Equal(AnalysisOutcomeKind.Completed, result.Value.Kind);
        Assert.Equal(1, harness.Detector.Calls);
        Assert.Equal(0, harness.Recognizer.Calls);
    }

    [Fact]
    public async Task HandleAsync_CorruptedImage_FailsAtDecodeWithoutDetecting()
    {
        var harness = new AnalysisHarness();
        harness.Verifier.Behavior = () => Result.Failure(AnalysisErrors.ImageUndecodable("not an image"));

        var result = await harness.Handler.HandleAsync(AnalysisHarness.Command());

        Assert.Equal(AnalysisOutcomeKind.Failed, result.Value.Kind);
        Assert.Equal(AnalysisFailureStage.Decode, result.Value.Stage);
        Assert.Equal(0, harness.Detector.Calls);
        Assert.Equal(0, harness.Recognizer.Calls);
    }

    [Fact]
    public async Task HandleAsync_MissingFile_FailsAtLoadWithoutRetry()
    {
        var harness = new AnalysisHarness();
        harness.Reader.Behavior = () => Result.Failure<Stream>(AnalysisErrors.ImageNotFound("2026/01/photo.jpg"));

        var result = await harness.Handler.HandleAsync(AnalysisHarness.Command());

        Assert.Equal(AnalysisOutcomeKind.Failed, result.Value.Kind);
        Assert.Equal(AnalysisFailureStage.Load, result.Value.Stage);
        Assert.Equal(0, harness.Verifier.Calls);
    }

    [Fact]
    public async Task HandleAsync_DetectStageTimeout_RequestsRetryAtDetect()
    {
        var harness = new AnalysisHarness();
        var detectorStarted = new TaskCompletionSource();
        harness.Detector.Behavior = async token =>
        {
            detectorStarted.SetResult();
            await Task.Delay(Timeout.Infinite, token);
            return Result.Success<IReadOnlyList<RawDetection>>([]);
        };

        var pending = harness.Handler.HandleAsync(AnalysisHarness.Command());
        await detectorStarted.Task;
        harness.Time.Advance(TimeSpan.FromSeconds(harness.Options.StageTimeoutSeconds + 1));
        var result = await pending;

        Assert.Equal(AnalysisOutcomeKind.RetryRequested, result.Value.Kind);
        Assert.Equal(AnalysisFailureStage.Detect, result.Value.Stage);
        Assert.Contains("did not finish", result.Value.Reason, StringComparison.Ordinal);
        Assert.Equal(0, harness.Recognizer.Calls);
    }

    [Fact]
    public async Task HandleAsync_DetectStageTimeoutOnLastAttempt_ReturnsRetriesExhausted()
    {
        var harness = new AnalysisHarness();
        var detectorStarted = new TaskCompletionSource();
        harness.Detector.Behavior = async token =>
        {
            detectorStarted.SetResult();
            await Task.Delay(Timeout.Infinite, token);
            return Result.Success<IReadOnlyList<RawDetection>>([]);
        };

        var pending = harness.Handler.HandleAsync(AnalysisHarness.Command(attempt: harness.Options.MaxRetries));
        await detectorStarted.Task;
        harness.Time.Advance(TimeSpan.FromSeconds(harness.Options.StageTimeoutSeconds + 1));
        var result = await pending;

        Assert.Equal(AnalysisOutcomeKind.RetriesExhausted, result.Value.Kind);
        Assert.Equal(AnalysisFailureStage.Detect, result.Value.Stage);
    }

    [Fact]
    public async Task HandleAsync_DetectorFails_RequestsRetryAndSkipsOcr()
    {
        var harness = new AnalysisHarness();
        harness.Detector.Behavior = _ => Task.FromResult(
            Result.Failure<IReadOnlyList<RawDetection>>(AnalysisErrors.DetectionFailed("session crashed")));

        var result = await harness.Handler.HandleAsync(AnalysisHarness.Command());

        Assert.Equal(AnalysisOutcomeKind.RetryRequested, result.Value.Kind);
        Assert.Equal(AnalysisFailureStage.Detect, result.Value.Stage);
        Assert.Contains("session crashed", result.Value.Reason, StringComparison.Ordinal);
        Assert.Equal(0, harness.Recognizer.Calls);
    }

    [Fact]
    public async Task HandleAsync_OcrFailsOnFirstAttempt_ReturnsFailedAtOcrWithoutRetry()
    {
        var harness = new AnalysisHarness();
        harness.Detector.Behavior = _ => Task.FromResult(Result.Success<IReadOnlyList<RawDetection>>(
            [new RawDetection("cup", 0.91, 10, 20, 30, 40)]));
        harness.Recognizer.Behavior = () => Result.Failure<TextRecognition>(AnalysisErrors.OcrFailed(1, "unreadable input"));

        var result = await harness.Handler.HandleAsync(AnalysisHarness.Command());

        Assert.Equal(AnalysisOutcomeKind.Failed, result.Value.Kind);
        Assert.Equal(AnalysisFailureStage.Ocr, result.Value.Stage);
        Assert.Contains("unreadable input", result.Value.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HandleAsync_OcrFailsOnRetryAttempt_ReturnsFailedAtOcr()
    {
        var harness = new AnalysisHarness();
        harness.Detector.Behavior = _ => Task.FromResult(Result.Success<IReadOnlyList<RawDetection>>(
            [new RawDetection("cup", 0.91, 10, 20, 30, 40)]));
        harness.Recognizer.Behavior = () => Result.Failure<TextRecognition>(AnalysisErrors.OcrTimeout(TimeSpan.FromSeconds(5)));

        var result = await harness.Handler.HandleAsync(AnalysisHarness.Command(attempt: 2));

        Assert.Equal(AnalysisOutcomeKind.Failed, result.Value.Kind);
        Assert.Equal(AnalysisFailureStage.Ocr, result.Value.Stage);
    }

    [Fact]
    public async Task HandleAsync_EmptyStorageKey_ReturnsValidationFailure()
    {
        var harness = new AnalysisHarness();
        var command = AnalysisHarness.Command() with { StorageKey = " " };

        var result = await harness.Handler.HandleAsync(command);

        Assert.True(result.IsFailure);
        Assert.Equal("Validation.StorageKey", result.Error.Code);
        Assert.Equal(0, harness.Reader.Calls);
    }

    [Fact]
    public void Constructor_HasNoPersistenceOrPublishingDependencies()
    {
        var dependencyTypes = typeof(AnalyzeImageHandler)
            .GetConstructors()
            .Single()
            .GetParameters()
            .Select(parameter => parameter.ParameterType)
            .ToHashSet();

        Assert.DoesNotContain(typeof(IAnalysisRepository), dependencyTypes);
        Assert.DoesNotContain(typeof(IUnitOfWork), dependencyTypes);
        Assert.DoesNotContain(typeof(IInboxStore), dependencyTypes);
        Assert.DoesNotContain(typeof(IOutboxWriter), dependencyTypes);
    }
}
