using System.Security.Cryptography;
using System.Text.Json;
using AgroLens.BuildingBlocks.Contracts;
using AgroLens.BuildingBlocks.Messaging.Outbox;
using Microsoft.Extensions.Logging;
using AgroLens.Images.Application.Abstractions;
using AgroLens.Images.Application.Abstractions.Messaging;
using AgroLens.Images.Domain.Common;
using AgroLens.Images.Domain.Images;

namespace AgroLens.Images.Application.UseCases.Images;

public sealed partial class UploadImageHandler(
    IImageStorage storage,
    IImageRepository images,
    IOutboxWriter outbox,
    IUnitOfWork unitOfWork,
    CapturedAtResolver capturedAtResolver,
    TimeProvider timeProvider,
    ILogger<UploadImageHandler> logger)
    : ICommandHandler<UploadImageCommand, UploadImageResult>
{
    private const string Producer = "images";

    public async Task<Result<UploadImageResult>> HandleAsync(
        UploadImageCommand command,
        CancellationToken ct = default)
    {
        var format = ImageSignature.Detect(command.Content);
        if (format is null)
        {
            return Error.Validation(UploadImageValidator.FileTypeProperty, "Only JPEG and PNG images are accepted.");
        }

        var resolved = capturedAtResolver.Resolve(command.CapturedAt, command.Content);
        if (resolved.IsFailure)
        {
            return resolved.Error;
        }

        var sha256 = Convert.ToHexStringLower(await SHA256.HashDataAsync(command.Content, ct));
        command.Content.Position = 0;

        var now = timeProvider.GetUtcNow();
        var id = Guid.CreateVersion7(now);
        var storageKey = $"{now:yyyy/MM/dd}/{id}.{format.Extension}";

        var registered = Image.Register(
            id,
            storageKey,
            format.ContentType,
            command.Content.Length,
            sha256,
            resolved.Value.Value,
            resolved.Value.Source,
            command.UploadedBy,
            timeProvider);
        if (registered.IsFailure)
        {
            return registered.Error;
        }

        var image = registered.Value;

        await storage.SaveAsync(storageKey, command.Content, ct);
        try
        {
            await images.AddAsync(image, ct);
            await outbox.AddAsync(BuildOutboxMessage(image, command.CorrelationId), ct);
            await unitOfWork.CommitAsync(ct);
        }
        catch
        {
            await DeleteOrphanAsync(storageKey);
            throw;
        }

        return new UploadImageResult(image.Id, image.Status.ToString());
    }

    private OutboxMessage BuildOutboxMessage(Image image, string correlationId)
    {
        var payload = new ImageUploadedV1(
            image.Id,
            image.StorageKey,
            image.ContentType,
            image.CapturedAt,
            image.Sha256);

        return new OutboxMessage
        {
            MessageId = Guid.CreateVersion7(),
            OccurredAt = timeProvider.GetUtcNow(),
            CorrelationId = correlationId,
            Type = nameof(ImageUploadedV1),
            Version = 1,
            Producer = Producer,
            Payload = JsonSerializer.Serialize(payload),
        };
    }

    private async Task DeleteOrphanAsync(string storageKey)
    {
        try
        {
            await storage.DeleteAsync(storageKey, CancellationToken.None);
        }
        catch (Exception ex)
        {
            LogOrphanedFile(logger, ex, storageKey);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Failed to delete file {StorageKey} after a database failure; manual cleanup required")]
    private static partial void LogOrphanedFile(ILogger logger, Exception exception, string storageKey);
}
