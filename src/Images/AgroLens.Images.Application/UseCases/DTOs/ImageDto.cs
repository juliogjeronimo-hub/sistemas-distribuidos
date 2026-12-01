using AgroLens.Images.Domain.Images;

namespace AgroLens.Images.Application.UseCases.DTOs;

public sealed record ImageDto(
    Guid Id,
    DateTimeOffset CapturedAt,
    string CapturedAtSource,
    DateTimeOffset UploadedAt,
    string ContentType,
    long SizeBytes,
    string Status,
    string? ProcessingError)
{
    public static ImageDto From(Image image) => new(
        image.Id,
        image.CapturedAt,
        image.CapturedAtSource.ToString(),
        image.UploadedAt,
        image.ContentType,
        image.SizeBytes,
        image.Status.ToString(),
        image.ProcessingError);
}
