using AgroLens.Vision.Domain.Common;

namespace AgroLens.Vision.Application.Ports;

public interface IObjectDetector
{
    ModelInfo Model { get; }

    Task<Result<IReadOnlyList<RawDetection>>> DetectAsync(Stream imageContent, CancellationToken cancellationToken);
}

public sealed record ModelInfo(string Name, string Version);

public sealed record RawDetection(
    string ClassName,
    double Confidence,
    double X,
    double Y,
    double Width,
    double Height);
