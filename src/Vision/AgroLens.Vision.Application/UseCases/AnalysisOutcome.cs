using AgroLens.Vision.Domain.Analyses;

namespace AgroLens.Vision.Application.UseCases;

public enum AnalysisOutcomeKind
{
    Completed = 0,
    Failed,
    RetryRequested,
    RetriesExhausted,
    AlreadyProcessed,
    ImageAlreadyAnalyzed,
}

public sealed record AnalysisOutcome(
    AnalysisOutcomeKind Kind,
    Guid? AnalysisId = null,
    AnalysisFailureStage? Stage = null,
    string? Reason = null,
    Analysis? Analysis = null)
{
    public static AnalysisOutcome Completed(Analysis analysis) =>
        new(AnalysisOutcomeKind.Completed, analysis.Id, Analysis: analysis);

    public static AnalysisOutcome Failed(Analysis analysis, AnalysisFailureStage stage, string reason) =>
        new(AnalysisOutcomeKind.Failed, analysis.Id, stage, reason, analysis);

    public static AnalysisOutcome RetriesExhausted(Analysis analysis, AnalysisFailureStage stage, string reason) =>
        new(AnalysisOutcomeKind.RetriesExhausted, analysis.Id, stage, reason, analysis);

    public static AnalysisOutcome RetryRequested(AnalysisFailureStage stage, string reason) =>
        new(AnalysisOutcomeKind.RetryRequested, Stage: stage, Reason: reason);

    public static AnalysisOutcome AlreadyProcessed() =>
        new(AnalysisOutcomeKind.AlreadyProcessed);

    public static AnalysisOutcome ImageAlreadyAnalyzed() =>
        new(AnalysisOutcomeKind.ImageAlreadyAnalyzed);
}
