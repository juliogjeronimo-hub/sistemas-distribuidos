namespace AgroLens.Images.Infrastructure.Data;

internal sealed class ImageOcrResultEntity
{
    public Guid ImageId { get; init; }
    public string Text { get; init; } = null!;
    public string Languages { get; init; } = null!;
    public DateTimeOffset CreatedAt { get; init; }
}
