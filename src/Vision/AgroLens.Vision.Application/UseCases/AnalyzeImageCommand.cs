using AgroLens.Vision.Application.Abstractions;

namespace AgroLens.Vision.Application.UseCases;

public sealed record AnalyzeImageCommand(
    Guid MessageId,
    Guid ImageId,
    string StorageKey,
    string CorrelationId,
    int Attempt) : ICommand<AnalysisOutcome>;
