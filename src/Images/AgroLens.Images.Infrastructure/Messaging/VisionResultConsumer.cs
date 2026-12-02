using System.Text.Json;
using AgroLens.BuildingBlocks.Contracts;
using AgroLens.BuildingBlocks.Messaging.RabbitMq;
using AgroLens.Images.Application.EventHandlers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;

namespace AgroLens.Images.Infrastructure.Messaging;

internal sealed partial class VisionResultConsumer(
    RabbitMqConnection connection,
    IServiceScopeFactory scopeFactory,
    ILogger<VisionResultConsumer> logger) : RabbitMqConsumer(connection)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    protected override string QueueName => "images.vision-results";

    protected override string RoutingKey => "vision.#";

    protected override async Task HandleAsync(
        ReadOnlyMemory<byte> body,
        IReadOnlyBasicProperties properties,
        CancellationToken cancellationToken)
    {
        if (!RabbitMqEnvelope.TryRead(properties, out var envelope))
        {
            LogInvalidEnvelope(logger, properties.MessageId);
            throw new InvalidDataException("Vision result rejected: the envelope has no valid MessageId or metadata.");
        }

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();

            switch (envelope.Type)
            {
                case nameof(ImageProcessingStartedV1):
                    var startedEvent = Deserialize<ImageProcessingStartedV1>(body);
                    await scope.ServiceProvider.GetRequiredService<ImageProcessingStartedHandler>()
                        .HandleAsync(envelope, startedEvent, cancellationToken);
                    break;

                case nameof(ImageAnalyzedV1):
                    var analyzedEvent = Deserialize<ImageAnalyzedV1>(body);
                    await scope.ServiceProvider.GetRequiredService<ImageAnalyzedHandler>()
                        .HandleAsync(envelope, analyzedEvent, cancellationToken);
                    break;

                case nameof(ImageAnalysisFailedV1):
                    var failedEvent = Deserialize<ImageAnalysisFailedV1>(body);
                    await scope.ServiceProvider.GetRequiredService<ImageAnalysisFailedHandler>()
                        .HandleAsync(envelope, failedEvent, cancellationToken);
                    break;

                default:
                    LogUnknownType(logger, envelope.Type);
                    break;
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogProcessingFailed(logger, ex, envelope.MessageId, envelope.Type);
            throw;
        }
    }

    private static TEvent Deserialize<TEvent>(ReadOnlyMemory<byte> body) where TEvent : class =>
        JsonSerializer.Deserialize<TEvent>(body.Span, JsonOptions)
        ?? throw new InvalidDataException($"Body of {typeof(TEvent).Name} is empty.");

    [LoggerMessage(Level = LogLevel.Error, Message = "Vision result without a valid envelope (MessageId {MessageId}); dead-lettering")]
    private static partial void LogInvalidEnvelope(ILogger logger, string? messageId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Ignoring vision result of unknown type {EventType}")]
    private static partial void LogUnknownType(ILogger logger, string eventType);

    [LoggerMessage(Level = LogLevel.Error, Message = "Failed to process vision result {MessageId} of type {EventType}")]
    private static partial void LogProcessingFailed(ILogger logger, Exception exception, Guid messageId, string eventType);
}
