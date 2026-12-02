using AgroLens.Vision.Application.Pipeline;
using AgroLens.Vision.Domain.Analyses;
using AgroLens.Vision.Domain.Common;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AgroLens.Vision.Application.UnitTests;

public class StageRunnerTests
{
    private readonly ManualTimeProvider _time = new();
    private readonly RecordingMetrics _metrics = new();
    private readonly VisionOptions _options = new() { StageTimeoutSeconds = 5 };

    private StageRunner CreateRunner() =>
        new(_time, _options, _metrics, NullLogger<StageRunner>.Instance);

    [Fact]
    public async Task RunAsync_ActionSucceeds_ReturnsValueAndRecordsStageDuration()
    {
        var runner = CreateRunner();

        var result = await runner.RunAsync(
            AnalysisFailureStage.Detect,
            _ => Task.FromResult(Result.Success(42)),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(42, result.Value);
        Assert.Null(result.Failure);
        Assert.Equal(AnalysisFailureStage.Detect, Assert.Single(_metrics.Stages));
    }

    [Fact]
    public async Task RunAsync_ActionNeverCompletes_ReturnsStageTimeoutWhenStageTimeoutElapses()
    {
        var runner = CreateRunner();
        var neverCompletes = new TaskCompletionSource<Result<int>>();

        var pending = runner.RunAsync(
            AnalysisFailureStage.Ocr,
            _ => neverCompletes.Task,
            CancellationToken.None);
        _time.Advance(TimeSpan.FromSeconds(5));
        var result = await pending;

        Assert.False(result.IsSuccess);
        Assert.Equal(AnalysisFailureStage.Ocr, result.Failure!.Stage);
        Assert.Equal(AnalysisErrors.StageTimeoutCode, result.Failure.Error.Code);
        Assert.False(result.Failure.IsPermanent);
    }

    [Fact]
    public async Task RunAsync_ExternalCancellation_ThrowsInsteadOfReturningFailure()
    {
        var runner = CreateRunner();
        using var cancellation = new CancellationTokenSource();
        var neverCompletes = new TaskCompletionSource<Result<int>>();

        var pending = runner.RunAsync(
            AnalysisFailureStage.Detect,
            _ => neverCompletes.Task,
            cancellation.Token);
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        Assert.Empty(_metrics.Stages);
    }

    [Fact]
    public async Task RunAsync_ActionReturnsFailure_ReturnsStageFailureWithSameError()
    {
        var runner = CreateRunner();
        var error = AnalysisErrors.OcrFailed(2, "bad language data");

        var result = await runner.RunAsync<int>(
            AnalysisFailureStage.Ocr,
            _ => Task.FromResult(Result.Failure<int>(error)),
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(AnalysisFailureStage.Ocr, result.Failure!.Stage);
        Assert.Equal(error, result.Failure.Error);
        Assert.False(result.Failure.IsPermanent);
    }

    [Fact]
    public async Task RunAsync_AdapterThrows_ReturnsTransientUnexpectedFailureAndLogsStage()
    {
        var runner = CreateRunner();

        var result = await runner.RunAsync<int>(
            AnalysisFailureStage.Detect,
            _ => throw new InvalidOperationException("native runtime crashed"),
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(AnalysisFailureStage.Detect, result.Failure!.Stage);
        Assert.Equal(AnalysisErrors.UnexpectedCode, result.Failure.Error.Code);
        Assert.Contains("native runtime crashed", result.Failure.Error.Message, StringComparison.Ordinal);
        Assert.False(result.Failure.IsPermanent);
    }

    [Fact]
    public async Task RunAsync_AdapterCancelsWithoutRequest_ReturnsUnexpectedInsteadOfTimeout()
    {
        var runner = CreateRunner();

        var result = await runner.RunAsync<int>(
            AnalysisFailureStage.Ocr,
            _ => throw new OperationCanceledException(),
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(AnalysisErrors.UnexpectedCode, result.Failure!.Error.Code);
    }

    [Fact]
    public async Task RunCheckAsync_CheckFails_ReturnsFailureWithSameError()
    {
        var runner = CreateRunner();
        var error = AnalysisErrors.ImageUndecodable("invalid header");

        var result = await runner.RunCheckAsync(
            AnalysisFailureStage.Decode,
            _ => Task.FromResult(Result.Failure(error)),
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(error, result.Failure!.Error);
        Assert.True(result.Failure.IsPermanent);
    }

    [Fact]
    public async Task RunCheckAsync_CheckSucceeds_ReturnsTrue()
    {
        var runner = CreateRunner();

        var result = await runner.RunCheckAsync(
            AnalysisFailureStage.Decode,
            _ => Task.FromResult(Result.Success()),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value);
    }
}
