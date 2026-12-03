using System.Text.Json;
using AgroLens.BuildingBlocks.Contracts;
using AgroLens.BuildingBlocks.Messaging.Inbox;
using AgroLens.BuildingBlocks.Messaging.Outbox;
using AgroLens.Vision.Application.Ports;
using AgroLens.Vision.Domain.Analyses;
using AgroLens.Vision.Domain.Common;

namespace AgroLens.Vision.Application.UseCases;

public sealed class AnalysisResultRecorder(
    IAnalysisRepository analyses,
    IInboxStore inbox,
    IOutboxWriter outbox,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IAnalysisResultRecorder
{
    private const string Producer = "vision";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<Result> RecordStartedAsync(ProcessImageUploadedCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var now = timeProvider.GetUtcNow();
        await outbox.AddAsync(
            new OutboxMessage
            {
                MessageId = Guid.CreateVersion7(),
                OccurredAt = now,
                CorrelationId = command.CorrelationId,
                CausationId = command.MessageId.ToString(),
                Type = nameof(ImageProcessingStartedV1),
                Version = 1,
                Producer = Producer,
                Payload = JsonSerializer.Serialize(new ImageProcessingStartedV1(command.ImageId, now), JsonOptions),
            },
            cancellationToken);

        return await unitOfWork.CommitAsync(cancellationToken);
    }

    public async Task<Result> RecordOutcomeAsync(
        ProcessImageUploadedCommand command,
        AnalysisOutcome outcome,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(outcome);
        var analysis = outcome.Analysis
            ?? throw new ArgumentException("The outcome must carry the Analysis aggregate.", nameof(outcome));

        var now = timeProvider.GetUtcNow();
        var (eventType, payload) = SerializeFinalEvent(analysis, outcome.Kind, now);

        await analyses.AddAsync(analysis, cancellationToken);
        await inbox.MarkProcessedAsync(
            new InboxMessage { MessageId = command.MessageId, Consumer = VisionConsumers.ImageUploaded, ProcessedAt = now },
            cancellationToken);
        await outbox.AddAsync(
            new OutboxMessage
            {
                MessageId = Guid.CreateVersion7(),
                OccurredAt = now,
                CorrelationId = command.CorrelationId,
                CausationId = command.MessageId.ToString(),
                Type = eventType,
                Version = 1,
                Producer = Producer,
                Payload = payload,
            },
            cancellationToken);

        return await unitOfWork.CommitAsync(cancellationToken);
    }

    public async Task<Result> RecordProcessedAsync(Guid messageId, CancellationToken cancellationToken)
    {
        await inbox.MarkProcessedAsync(
            new InboxMessage { MessageId = messageId, Consumer = VisionConsumers.ImageUploaded, ProcessedAt = timeProvider.GetUtcNow() },
            cancellationToken);

        return await unitOfWork.CommitAsync(cancellationToken);
    }

    private static (string Type, string Payload) SerializeFinalEvent(
        Analysis analysis,
        AnalysisOutcomeKind kind,
        DateTimeOffset now) =>
        kind switch
        {
            AnalysisOutcomeKind.Completed => (
                nameof(ImageAnalyzedV1),
                JsonSerializer.Serialize(ToAnalyzed(analysis, now), JsonOptions)),
            AnalysisOutcomeKind.Failed or AnalysisOutcomeKind.RetriesExhausted => (
                nameof(ImageAnalysisFailedV1),
                JsonSerializer.Serialize(
                    new ImageAnalysisFailedV1(
                        analysis.ImageId,
                        analysis.FailureStage?.ToString() ?? string.Empty,
                        analysis.FailureReason ?? string.Empty,
                        now),
                    JsonOptions)),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Only final outcomes are recorded."),
        };

    private static ImageAnalyzedV1 ToAnalyzed(Analysis analysis, DateTimeOffset now) =>
        new(
            analysis.ImageId,
            analysis.Id,
            analysis.Detections
                .Select(detection => new ImageAnalyzedV1.Detection(
                    detection.ClassName,
                    detection.Confidence,
                    detection.X,
                    detection.Y,
                    detection.Width,
                    detection.Height))
                .ToList(),
            analysis.Ocr?.Text ?? string.Empty,
            analysis.Ocr?.Languages ?? string.Empty,
            analysis.ModelName ?? string.Empty,
            analysis.ModelVersion ?? string.Empty,
            analysis.DetectDurationMs,
            analysis.Ocr?.DurationMs ?? 0,
            now);
}
