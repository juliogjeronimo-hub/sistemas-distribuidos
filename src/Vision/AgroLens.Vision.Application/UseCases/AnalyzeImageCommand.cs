using AgroLens.Vision.Application.Abstractions;

namespace AgroLens.Vision.Application.UseCases;

public sealed record AnalyzeImageCommand(
    Guid ImageId,
    string StorageKey) : ICommand<Guid>;
