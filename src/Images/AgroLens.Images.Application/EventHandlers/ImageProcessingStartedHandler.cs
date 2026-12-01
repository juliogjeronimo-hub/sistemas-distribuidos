using AgroLens.BuildingBlocks.Contracts;
using AgroLens.BuildingBlocks.Messaging.Inbox;
using AgroLens.Images.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace AgroLens.Images.Application.EventHandlers;

internal sealed class ImageProcessingStartedHandler(
    IImageRepository images,
    IInboxStore inbox,
    IUnitOfWork uow,
    ILogger<ImageProcessingStartedHandler> logger)
{
    private const string ConsumerName = "images.image-processing-started-v1";

    public async Task HandleAsync(EventEnvelope envelope, ImageProcessingStartedV1 @event, CancellationToken ct)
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
                "Received ImageProcessingStartedV1 for non-existent image {ImageId}",
                @event.ImageId);
            return;
        }

        var result = image.MarkProcessingStarted(@event.StartedAt);
        if (result.IsFailure)
        {
            logger.LogWarning(
                "Failed to mark image {ImageId} as processing started: {Error}",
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
