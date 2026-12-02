using AgroLens.BuildingBlocks.Contracts;
using AgroLens.BuildingBlocks.Messaging.Inbox;
using AgroLens.Images.Application.Abstractions;
using AgroLens.Images.Domain.Images;
using Microsoft.Extensions.Logging;

namespace AgroLens.Images.Application.EventHandlers;

public sealed partial class ImageAnalyzedHandler(
    IImageRepository images,
    IInboxStore inbox,
    IUnitOfWork uow,
    TimeProvider timeProvider,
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

        var image = await images.GetForUpdateAsync(@event.ImageId, ct);
        if (image == null)
        {
            LogImageNotFound(logger, @event.ImageId);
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
            timeProvider.GetUtcNow());

        var result = image.CompleteAnalysis(detections, ocrResult, @event.CompletedAt);
        if (result.IsFailure)
        {
            LogCompletionRejected(logger, @event.ImageId, result.Error.Message);
            return;
        }

        images.AddAnalysisResults(image);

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

    [LoggerMessage(Level = LogLevel.Warning, Message = "Received ImageAnalyzedV1 for non-existent image {ImageId}")]
    private static partial void LogImageNotFound(ILogger logger, Guid imageId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to complete analysis for image {ImageId}: {Error}")]
    private static partial void LogCompletionRejected(ILogger logger, Guid imageId, string error);
}
