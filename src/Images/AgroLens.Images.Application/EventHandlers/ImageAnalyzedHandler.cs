using AgroLens.BuildingBlocks.Contracts;
using AgroLens.BuildingBlocks.Messaging.Inbox;
using AgroLens.Images.Application.Abstractions;
using AgroLens.Images.Domain.Images;
using Microsoft.Extensions.Logging;

namespace AgroLens.Images.Application.EventHandlers;

internal sealed class ImageAnalyzedHandler(
    IImageRepository images,
    IInboxStore inbox,
    IUnitOfWork uow,
    ILogger<ImageAnalyzedHandler> logger)
{
    private const string ConsumerName = "images.image-analyzed-v1";

    public async Task HandleAsync(EventEnvelope envelope, ImageAnalyzedV1 @event, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        ArgumentNullException.ThrowIfNull(@event);

        if (await inbox.HasProcessedAsync(envelope.MessageId, ConsumerName, ct))
        {
            return;
        }

        var image = await images.GetByIdAsync(@event.ImageId, ct);
        if (image == null)
        {
            logger.LogWarning(
                "Received ImageAnalyzedV1 for non-existent image {ImageId}",
                @event.ImageId);
            return;
        }

        var detections = @event.Detections
            .Select(d => new Detection(
                d.ClassName,
                d.Confidence,
                d.X,
                d.Y,
                d.Width,
                d.Height))
            .ToList();

        var ocrResult = new OcrResult(
            @event.OcrText,
            @event.OcrLanguages,
            DateTimeOffset.UtcNow);

        var result = image.CompleteAnalysis(detections, ocrResult, @event.CompletedAt);
        if (result.IsFailure)
        {
            logger.LogWarning(
                "Failed to complete analysis for image {ImageId}: {Error}",
                @event.ImageId,
                result.Error.Message);
            return;
        }

        await inbox.MarkProcessedAsync(
            new InboxMessage { MessageId = envelope.MessageId, Consumer = ConsumerName },
            ct);

        await uow.CommitAsync(ct);
    }
}
