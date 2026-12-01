using System.Text.Json;
using AgroLens.BuildingBlocks.Contracts;
using AgroLens.BuildingBlocks.Messaging.RabbitMq;
using AgroLens.Images.Application.EventHandlers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AgroLens.Images.Infrastructure.Messaging;

internal sealed class VisionResultConsumer(
    RabbitMqConnection connection,
    IServiceScopeFactory scopeFactory,
    ILogger<VisionResultConsumer> logger) : RabbitMqConsumer(connection)
{
    protected override string QueueName => "images.vision-results";

    protected override string RoutingKey => "vision.image-*.v1";

    protected override async Task ProcessAsync(BasicDeliverEventArgs args, CancellationToken cancellationToken)
    {
        try
        {
            var properties = args.BasicProperties;
            var messageId = properties?.Headers?["MessageId"] is byte[] msgIdBytes
                ? new Guid(msgIdBytes)
                : Guid.NewGuid();

            var body = args.Body.ToArray();
            var json = System.Text.Encoding.UTF8.GetString(body);

            var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
            var envelope = JsonSerializer.Deserialize<EventEnvelope>(json, options)
                ?? throw new InvalidOperationException("Failed to deserialize event envelope");

            await using var scope = scopeFactory.CreateAsyncScope();

            if (envelope.Type == nameof(ImageProcessingStartedV1))
            {
                var @event = JsonSerializer.Deserialize<ImageProcessingStartedV1>(envelope.Payload, options)
                    ?? throw new InvalidOperationException("Failed to deserialize ImageProcessingStartedV1");
                var handler = scope.ServiceProvider.GetRequiredService<ImageProcessingStartedHandler>();
                await handler.HandleAsync(envelope with { MessageId = messageId }, @event, cancellationToken);
            }
            else if (envelope.Type == nameof(ImageAnalyzedV1))
            {
                var @event = JsonSerializer.Deserialize<ImageAnalyzedV1>(envelope.Payload, options)
                    ?? throw new InvalidOperationException("Failed to deserialize ImageAnalyzedV1");
                var handler = scope.ServiceProvider.GetRequiredService<ImageAnalyzedHandler>();
                await handler.HandleAsync(envelope with { MessageId = messageId }, @event, cancellationToken);
            }
            else if (envelope.Type == nameof(ImageAnalysisFailedV1))
            {
                var @event = JsonSerializer.Deserialize<ImageAnalysisFailedV1>(envelope.Payload, options)
                    ?? throw new InvalidOperationException("Failed to deserialize ImageAnalysisFailedV1");
                var handler = scope.ServiceProvider.GetRequiredService<ImageAnalysisFailedHandler>();
                await handler.HandleAsync(envelope with { MessageId = messageId }, @event, cancellationToken);
            }
            else
            {
                logger.LogWarning("Received unknown event type: {EventType}", envelope.Type);
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error processing vision result event");
            throw;
        }
    }
}
