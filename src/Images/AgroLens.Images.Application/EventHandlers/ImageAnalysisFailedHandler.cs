using AgroLens.BuildingBlocks.Contracts;
using AgroLens.BuildingBlocks.Messaging.Inbox;
using AgroLens.Images.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace AgroLens.Images.Application.EventHandlers;

internal sealed class ImageAnalysisFailedHandler(
    IImageRepository images,
    IInboxStore inbox,
    IUnitOfWork uow,
    ILogger<ImageAnalysisFailedHandler> logger)
{
    private const string ConsumerName = "images.image-analysis-failed-v1";

    public async Task HandleAsync(EventEnvelope envelope, ImageAnalysisFailedV1 @event, CancellationToken ct)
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
                "Received ImageAnalysisFailedV1 for non-existent image {ImageId}",
                @event.ImageId);
            return;
        }

        var reason = $"{@event.Stage}: {@event.Reason}";
        var result = image.FailAnalysis(reason, @event.FailedAt);
        if (result.IsFailure)
        {
            logger.LogWarning(
                "Failed to mark image {ImageId} as failed: {Error}",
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
