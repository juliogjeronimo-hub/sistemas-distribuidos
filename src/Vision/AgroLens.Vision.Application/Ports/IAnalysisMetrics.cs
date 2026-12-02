using AgroLens.Vision.Application.UseCases;
using AgroLens.Vision.Domain.Analyses;

namespace AgroLens.Vision.Application.Ports;

public interface IAnalysisMetrics
{
    void RecordStageDuration(AnalysisFailureStage stage, TimeSpan duration);

    void RecordDetections(IEnumerable<string> classNames);

    void RecordOutcome(AnalysisOutcomeKind kind);
}
