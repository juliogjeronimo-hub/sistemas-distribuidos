using AgroLens.BuildingBlocks.Contracts;
using AgroLens.BuildingBlocks.Messaging.Inbox;
using AgroLens.Images.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace AgroLens.Images.Application.EventHandlers;

public sealed partial class ImageProcessingStartedHandler(
    IImageRepository images,
    IInboxStore inbox,
    IUnitOfWork uow,
    TimeProvider timeProvider,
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

        var image = await images.GetForUpdateAsync(@event.ImageId, ct);
        if (image == null)
        {
            LogImageNotFound(logger, @event.ImageId);
            return;
        }

        var result = image.MarkProcessingStarted(@event.StartedAt);
        if (result.IsFailure)
        {
            LogTransitionRejected(logger, @event.ImageId, result.Error.Message);
            return;
        }

        await inbox.MarkProcessedAsync(
            new InboxMessage
            {
                MessageId = envelope.MessageId,
                Consumer = ConsumerName,
                ProcessedAt = timeProvider.GetUtcNow(),
            },
            ct);

        await uow.CommitAsync(ct);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Received ImageProcessingStartedV1 for non-existent image {ImageId}")]
    private static partial void LogImageNotFound(ILogger logger, Guid imageId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to mark image {ImageId} as processing started: {Error}")]
    private static partial void LogTransitionRejected(ILogger logger, Guid imageId, string error);
}
