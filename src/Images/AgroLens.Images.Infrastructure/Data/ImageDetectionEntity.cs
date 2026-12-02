namespace AgroLens.Images.Infrastructure.Data;

internal sealed class ImageDetectionEntity
{
    public long Id { get; init; }
    public Guid ImageId { get; init; }
    public string ClassName { get; init; } = null!;
    public double Confidence { get; init; }
    public double X { get; init; }
    public double Y { get; init; }
    public double Width { get; init; }
    public double Height { get; init; }
}
