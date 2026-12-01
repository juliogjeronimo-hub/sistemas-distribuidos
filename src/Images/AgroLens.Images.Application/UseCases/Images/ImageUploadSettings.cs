namespace AgroLens.Images.Application.UseCases.Images;

public sealed record ImageUploadSettings(
    long MaxFileSizeBytes = 10 * 1024 * 1024,
    string DefaultTimeZone = "America/Sao_Paulo");
