using AgroLens.Vision.Application.UseCases;
using AgroLens.Vision.Domain.Common;

namespace AgroLens.Vision.Application.Ports;

public interface IAnalysisResultRecorder
{
    Task<Result> RecordStartedAsync(ProcessImageUploadedCommand command, CancellationToken cancellationToken);

    Task<Result> RecordOutcomeAsync(ProcessImageUploadedCommand command, AnalysisOutcome outcome, CancellationToken cancellationToken);

    Task<Result> RecordProcessedAsync(Guid messageId, CancellationToken cancellationToken);
}
