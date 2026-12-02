using AgroLens.BuildingBlocks.Contracts;
using AgroLens.BuildingBlocks.Messaging.Inbox;
using AgroLens.Images.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace AgroLens.Images.Application.EventHandlers;

public sealed partial class ImageAnalysisFailedHandler(
    IImageRepository images,
    IInboxStore inbox,
    IUnitOfWork uow,
    TimeProvider timeProvider,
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

        var image = await images.GetForUpdateAsync(@event.ImageId, ct);
        if (image == null)
        {
            LogImageNotFound(logger, @event.ImageId);
            return;
        }

        var reason = $"{@event.Stage}: {@event.Reason}";
        var result = image.FailAnalysis(reason, @event.FailedAt);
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

    [LoggerMessage(Level = LogLevel.Warning, Message = "Received ImageAnalysisFailedV1 for non-existent image {ImageId}")]
    private static partial void LogImageNotFound(ILogger logger, Guid imageId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to mark image {ImageId} as failed: {Error}")]
    private static partial void LogTransitionRejected(ILogger logger, Guid imageId, string error);
}
