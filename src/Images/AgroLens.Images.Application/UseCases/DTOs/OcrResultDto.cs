using AgroLens.Images.Domain.Images;

namespace AgroLens.Images.Application.UseCases.DTOs;

public sealed record OcrResultDto(
    string Text,
    string Languages,
    DateTimeOffset CreatedAt)
{
    public static OcrResultDto? From(OcrResult? ocr) => ocr == null
        ? null
        : new(ocr.Text, ocr.Languages, ocr.CreatedAt);
}
