using AgroLens.BuildingBlocks.Messaging.Inbox;
using AgroLens.Vision.Application.Abstractions;
using AgroLens.Vision.Application.Ports;
using AgroLens.Vision.Domain.Common;

namespace AgroLens.Vision.Application.UseCases;

public sealed class ProcessImageUploadedHandler(
    ICommandHandler<AnalyzeImageCommand, AnalysisOutcome> analyzer,
    IAnalysisRepository analyses,
    IInboxStore inbox,
    IAnalysisResultRecorder recorder) : ICommandHandler<ProcessImageUploadedCommand, AnalysisOutcome>
{
    public async Task<Result<AnalysisOutcome>> HandleAsync(ProcessImageUploadedCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (await inbox.HasProcessedAsync(command.MessageId, VisionConsumers.ImageUploaded, ct))
        {
            return AnalysisOutcome.AlreadyProcessed();
        }

        // A new MessageId for an image that already has an analysis must not run the engine again.
        if (await analyses.ExistsForImageAsync(command.ImageId, ct))
        {
            var skipped = await recorder.RecordProcessedAsync(command.MessageId, ct);
            if (skipped.IsFailure)
            {
                return skipped.Error;
            }

            return AnalysisOutcome.ImageAlreadyAnalyzed();
        }

        // Only the first delivery announces the start; retries would send a second Started for the same image.
        if (command.Attempt == 0)
        {
            var started = await recorder.RecordStartedAsync(command, ct);
            if (started.IsFailure)
            {
                return started.Error;
            }
        }

        var analysis = await analyzer.HandleAsync(
            new AnalyzeImageCommand(command.MessageId, command.ImageId, command.StorageKey, command.CorrelationId, command.Attempt),
            ct);
        if (analysis.IsFailure)
        {
            return analysis.Error;
        }

        // Retry requests keep the message unrecorded so the redelivery runs the engine again.
        if (analysis.Value.Kind == AnalysisOutcomeKind.RetryRequested)
        {
            return analysis.Value;
        }

        var recorded = await recorder.RecordOutcomeAsync(command, analysis.Value, ct);
        if (recorded.IsSuccess)
        {
            return analysis.Value;
        }

        // The unique index on image_id rejected a concurrent analysis of the same image.
        if (recorded.Error.Code == AnalysisErrors.ImageAlreadyAnalyzedCode)
        {
            return AnalysisOutcome.ImageAlreadyAnalyzed();
        }

        return recorded.Error;
    }
}
