using AgroLens.Vision.Application.Abstractions;

namespace AgroLens.Vision.Application.UseCases;

public sealed record ProcessImageUploadedCommand(
    Guid MessageId,
    Guid ImageId,
    string StorageKey,
    string CorrelationId,
    int Attempt) : ICommand<AnalysisOutcome>;
