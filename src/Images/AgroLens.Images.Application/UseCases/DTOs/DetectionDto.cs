using AgroLens.Images.Domain.Images;

namespace AgroLens.Images.Application.UseCases.DTOs;

public sealed record DetectionDto(
    string ClassName,
    double Confidence,
    double X,
    double Y,
    double Width,
    double Height)
{
    public static DetectionDto From(Detection detection) => new(
        detection.ClassName,
        detection.Confidence,
        detection.X,
        detection.Y,
        detection.Width,
        detection.Height);
}
