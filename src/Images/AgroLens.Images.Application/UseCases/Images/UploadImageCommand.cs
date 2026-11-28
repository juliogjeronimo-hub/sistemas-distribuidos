using AgroLens.Images.Application.Abstractions.Messaging;

namespace AgroLens.Images.Application.UseCases.Images;

public sealed record UploadImageCommand(
    Stream Content,
    DateTimeOffset? CapturedAt,
    string UploadedBy,
    string CorrelationId) : ICommand<UploadImageResult>;

public sealed record UploadImageResult(Guid Id, string Status);
