namespace AgroLens.BuildingBlocks.Contracts;

public sealed record ImageAnalyzedV1(
    Guid ImageId,
    Guid AnalysisId,
    IReadOnlyList<ImageAnalyzedV1.Detection> Detections,
    string OcrText,
    string OcrLanguages,
    string ModelName,
    string ModelVersion,
    long DetectDurationMs,
    long OcrDurationMs,
    DateTimeOffset CompletedAt)
{
    public const string RoutingKey = "vision.image-analyzed.v1";

    public sealed record Detection(
        string ClassName,
        double Confidence,
        double X,
        double Y,
        double Width,
        double Height);
}
