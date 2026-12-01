using AgroLens.Vision.Application.Abstractions;
using AgroLens.Vision.Application.Ports;
using AgroLens.Vision.Domain.Analyses;

namespace AgroLens.Vision.Application.UseCases;

public sealed class AnalyzeImageHandler(
    IObjectDetector objectDetector,
    ITextRecognizer textRecognizer,
    TimeProvider timeProvider) : ICommandHandler<AnalyzeImageCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(AnalyzeImageCommand command, CancellationToken ct = default)
    {
        var analysisId = Guid.CreateVersion7();
        var now = timeProvider.GetUtcNow();

        var analysis = Analysis.Start(analysisId, command.ImageId, now);
        if (analysis.IsFailure)
            return Result.Failure<Guid>(analysis.Error);

        return Result.Success(analysisId);
    }
}
