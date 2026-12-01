namespace AgroLens.Vision.Application.Ports;

public interface IObjectDetector
{
    Task<IReadOnlyList<RawDetection>> DetectAsync(Stream imageContent, CancellationToken cancellationToken);
}

public sealed record RawDetection(
    string ClassName,
    double Confidence,
    double X,
    double Y,
    double Width,
    double Height);
