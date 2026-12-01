namespace AgroLens.Images.Domain.Images;

public sealed record OcrResult(
    string Text,
    string Languages,
    DateTimeOffset CreatedAt);
