namespace AgroLens.BuildingBlocks.Contracts;

public sealed record ImageProcessingStartedV1(
    Guid ImageId,
    DateTimeOffset StartedAt)
{
    public const string RoutingKey = "vision.image-processing-started.v1";
}
