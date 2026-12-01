namespace AgroLens.BuildingBlocks.Contracts;

public sealed record ImageAnalysisFailedV1(
    Guid ImageId,
    string Stage,
    string Reason,
    DateTimeOffset FailedAt)
{
    public const string RoutingKey = "vision.image-analysis-failed.v1";
}
