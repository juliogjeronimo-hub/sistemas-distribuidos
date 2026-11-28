namespace AgroLens.BuildingBlocks.Contracts;

public sealed record ImageUploadedV1(
    Guid ImageId,
    string StorageKey,
    string ContentType,
    DateTimeOffset CapturedAt,
    string Sha256)
{
    public const string RoutingKey = "images.image-uploaded.v1";
}
