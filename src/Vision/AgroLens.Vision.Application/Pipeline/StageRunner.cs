using AgroLens.Vision.Application.Ports;
using AgroLens.Vision.Domain.Analyses;
using AgroLens.Vision.Domain.Common;
using Microsoft.Extensions.Logging;

namespace AgroLens.Vision.Application.Pipeline;

public sealed partial class StageRunner(
    TimeProvider timeProvider,
    VisionOptions options,
    IAnalysisMetrics metrics,
    ILogger<StageRunner> logger)
{
    public async Task<StageResult<T>> RunAsync<T>(
        AnalysisFailureStage stage,
        Func<CancellationToken, Task<Result<T>>> action,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(action);

        var startedAt = timeProvider.GetTimestamp();
        var stageTimeout = TimeSpan.FromSeconds(options.StageTimeoutSeconds);
        using var timeout = new CancellationTokenSource(stageTimeout, timeProvider);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);

        StageFailure failure;
        try
        {
            var result = await action(linked.Token).WaitAsync(linked.Token);
            if (result.IsSuccess)
            {
                return Finish(stage, startedAt, elapsed => StageResult.Succeeded(result.Value, elapsed));
            }

            failure = new StageFailure(stage, result.Error);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            var error = timeout.IsCancellationRequested
                ? AnalysisErrors.StageTimeout(stageTimeout)
                : AnalysisErrors.Unexpected("adapter canceled without a request from the caller");
            failure = new StageFailure(stage, error);
        }
#pragma warning disable CA1031 // Any adapter failure is converted into a retryable stage failure and logged with its stage.
        catch (Exception ex) when (ex is not OperationCanceledException)
#pragma warning restore CA1031
        {
            LogStageThrew(logger, ex, stage);
            failure = new StageFailure(stage, AnalysisErrors.Unexpected(ex.Message));
        }

        return Finish(stage, startedAt, elapsed => StageResult.Failed<T>(failure, elapsed));
    }

    public async Task<StageResult<bool>> RunCheckAsync(
        AnalysisFailureStage stage,
        Func<CancellationToken, Task<Result>> action,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(action);

        return await RunAsync(
            stage,
            async token =>
            {
                var result = await action(token);
                return result.IsSuccess ? Result.Success(true) : Result.Failure<bool>(result.Error);
            },
            cancellationToken);
    }

    private StageResult<T> Finish<T>(
        AnalysisFailureStage stage,
        long startedAt,
        Func<long, StageResult<T>> build)
    {
        var elapsed = timeProvider.GetElapsedTime(startedAt);
        metrics.RecordStageDuration(stage, elapsed);
        return build((long)elapsed.TotalMilliseconds);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Stage {Stage} threw an unexpected exception")]
    private static partial void LogStageThrew(ILogger logger, Exception exception, AnalysisFailureStage stage);
}
