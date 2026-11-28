using System.Text.Json;
using AgroLens.BuildingBlocks.Contracts;
using RabbitMQ.Client;

namespace AgroLens.BuildingBlocks.Messaging.RabbitMq;

public sealed class RabbitMqEventBus(RabbitMqConnection connection) : IEventBus, IAsyncDisposable
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    private readonly SemaphoreSlim gate = new(1, 1);
    private IChannel? channel;

    public async Task PublishAsync<TEvent>(
        EventEnvelope envelope,
        TEvent integrationEvent,
        CancellationToken cancellationToken)
        where TEvent : IIntegrationEvent
    {
        ArgumentNullException.ThrowIfNull(envelope);
        ArgumentNullException.ThrowIfNull(integrationEvent);

        var body = JsonSerializer.SerializeToUtf8Bytes(integrationEvent, SerializerOptions);
        var routingKey = RabbitMqTopology.BuildRoutingKey(envelope.Producer, envelope.Type, envelope.Version);

        var properties = new BasicProperties
        {
            MessageId = envelope.MessageId.ToString(),
            CorrelationId = envelope.CorrelationId,
            Type = envelope.Type,
            AppId = envelope.Producer,
            Timestamp = new AmqpTimestamp(envelope.OccurredAt.ToUnixTimeSeconds()),
            ContentType = "application/json",
            DeliveryMode = DeliveryModes.Persistent,
            Headers = new Dictionary<string, object?>
            {
                ["OccurredAt"] = envelope.OccurredAt.UtcDateTime.ToString("O"),
                ["CausationId"] = envelope.CausationId,
                ["Version"] = envelope.Version,
            },
        };

        await gate.WaitAsync(cancellationToken);
        try
        {
            var current = await GetChannelAsync(cancellationToken);
            await current.BasicPublishAsync(
                RabbitMqTopology.EventsExchange,
                routingKey,
                mandatory: true,
                basicProperties: properties,
                body: body,
                cancellationToken: cancellationToken);
        }
        finally
        {
            gate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (channel is not null)
        {
            await channel.DisposeAsync();
        }

        gate.Dispose();
    }

    private async Task<IChannel> GetChannelAsync(CancellationToken cancellationToken)
    {
        if (channel is { IsOpen: true })
        {
            return channel;
        }

        if (channel is not null)
        {
            await channel.DisposeAsync();
        }

        var amqp = await connection.GetConnectionAsync(cancellationToken);
        var options = new CreateChannelOptions(
            publisherConfirmationsEnabled: true,
            publisherConfirmationTrackingEnabled: true);

        channel = await amqp.CreateChannelAsync(options, cancellationToken);
        await RabbitMqTopology.DeclareExchangeAsync(channel, cancellationToken);
        return channel;
    }
}
