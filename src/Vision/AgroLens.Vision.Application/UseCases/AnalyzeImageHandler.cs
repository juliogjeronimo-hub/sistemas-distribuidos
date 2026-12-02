using AgroLens.Vision.Application.Abstractions;
using AgroLens.Vision.Application.Pipeline;
using AgroLens.Vision.Domain.Analyses;
using AgroLens.Vision.Domain.Common;

namespace AgroLens.Vision.Application.UseCases;

public sealed class AnalyzeImageHandler(
    IImageAnalysisPipeline pipeline,
    DetectionPolicy detectionPolicy,
    VisionOptions options,
    TimeProvider timeProvider) : ICommandHandler<AnalyzeImageCommand, AnalysisOutcome>
{
    public async Task<Result<AnalysisOutcome>> HandleAsync(AnalyzeImageCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var invalid = Validate(command);
        if (invalid is not null)
        {
            return invalid;
        }

        var result = await pipeline.RunAsync(command.StorageKey, ct);
        return result.IsSuccess
            ? Complete(command, result.Output)
            : Fail(command, result.Failure);
    }

    private Result<AnalysisOutcome> Complete(AnalyzeImageCommand command, PipelineOutput output)
    {
        var analysis = BuildCompleted(command, output);
        if (analysis.IsFailure)
        {
            return Fail(command, new StageFailure(AnalysisFailureStage.Detect, AnalysisErrors.InvalidResult(analysis.Error.Message)));
        }

        return AnalysisOutcome.Completed(analysis.Value);
    }

    private Result<AnalysisOutcome> Fail(AnalyzeImageCommand command, StageFailure failure)
    {
        var retryable = IsRetryable(failure);
        if (retryable && command.Attempt < options.MaxRetries)
        {
            return AnalysisOutcome.RetryRequested(failure.Stage, failure.Reason);
        }

        var analysis = BuildFailed(command, failure);
        if (analysis.IsFailure)
        {
            return analysis.Error;
        }

        return retryable
            ? AnalysisOutcome.RetriesExhausted(analysis.Value, failure.Stage, failure.Reason)
            : AnalysisOutcome.Failed(analysis.Value, failure.Stage, failure.Reason);
    }

    // OCR failures are final on the first attempt (no RetryRequested), so only non-OCR transient failures retry.
    private static bool IsRetryable(StageFailure failure) =>
        !failure.IsPermanent && failure.Stage != AnalysisFailureStage.Ocr;

    private Result<Analysis> BuildCompleted(AnalyzeImageCommand command, PipelineOutput output)
    {
        var analysis = Analysis.Start(Guid.CreateVersion7(), command.ImageId, timeProvider.GetUtcNow());
        if (analysis.IsFailure)
        {
            return analysis;
        }

        OcrResult? ocr = null;
        if (output.Ocr is not null)
        {
            var created = OcrResult.Create(output.Ocr.Text, output.Ocr.Languages, output.Ocr.DurationMs);
            if (created.IsFailure)
            {
                return created.Error;
            }

            ocr = created.Value;
        }

        return analysis.Value.Complete(
            output.Detections,
            detectionPolicy,
            ocr,
            output.Model.Name,
            output.Model.Version,
            output.DetectDurationMs);
    }

    private Result<Analysis> BuildFailed(AnalyzeImageCommand command, StageFailure failure)
    {
        var analysis = Analysis.Start(Guid.CreateVersion7(), command.ImageId, timeProvider.GetUtcNow());
        return analysis.IsFailure ? analysis : analysis.Value.Fail(failure.Stage, failure.Reason);
    }

    private static Error? Validate(AnalyzeImageCommand command)
    {
        if (command.MessageId == Guid.Empty)
        {
            return Error.Validation(nameof(command.MessageId), "MessageId is required.");
        }

        if (command.ImageId == Guid.Empty)
        {
            return Error.Validation(nameof(command.ImageId), "ImageId is required.");
        }

        return string.IsNullOrWhiteSpace(command.StorageKey)
            ? Error.Validation(nameof(command.StorageKey), "StorageKey is required.")
            : null;
    }
}
