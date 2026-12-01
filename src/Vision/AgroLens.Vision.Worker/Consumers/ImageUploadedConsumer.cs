using AgroLens.BuildingBlocks.Contracts;
using AgroLens.BuildingBlocks.Messaging;
using AgroLens.BuildingBlocks.Messaging.RabbitMq;
using RabbitMQ.Client;
using System.Text.Json;

namespace AgroLens.Vision.Worker.Consumers;

internal sealed class ImageUploadedConsumer(RabbitMqConnection connection) : RabbitMqConsumer(connection)
{
    protected override string QueueName => ImageUploadedV1.RoutingKey;

    protected override string RoutingKey => ImageUploadedV1.RoutingKey;

    protected override ushort PrefetchCount => 1;

    protected override async Task HandleAsync(
        ReadOnlyMemory<byte> body,
        IReadOnlyBasicProperties properties,
        CancellationToken cancellationToken)
    {
        var json = System.Text.Encoding.UTF8.GetString(body.Span);
        var evt = JsonSerializer.Deserialize<ImageUploadedV1>(json);
        
        if (evt == null)
        {
            throw new InvalidOperationException("Failed to deserialize ImageUploadedV1 event.");
        }

        await Task.CompletedTask;
    }
}
