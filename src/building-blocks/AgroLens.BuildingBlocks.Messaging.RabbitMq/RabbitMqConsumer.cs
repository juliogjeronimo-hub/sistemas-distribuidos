using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace AgroLens.BuildingBlocks.Messaging.RabbitMq;

public abstract class RabbitMqConsumer(RabbitMqConnection connection) : BackgroundService
{
    protected abstract string QueueName { get; }

    protected abstract string RoutingKey { get; }

    protected virtual ushort PrefetchCount => 10;

    protected abstract Task HandleAsync(
        ReadOnlyMemory<byte> body,
        IReadOnlyBasicProperties properties,
        CancellationToken cancellationToken);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var amqp = await connection.GetConnectionAsync(stoppingToken);
        await using var channel = await amqp.CreateChannelAsync(cancellationToken: stoppingToken);

        await RabbitMqTopology.DeclareConsumerQueueAsync(channel, QueueName, RoutingKey, stoppingToken);
        await channel.BasicQosAsync(0, PrefetchCount, global: false, cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += (_, args) => ProcessAsync(channel, args, stoppingToken);

        await channel.BasicConsumeAsync(QueueName, autoAck: false, consumer, stoppingToken);

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // Host is shutting down.
        }
    }

    private async Task ProcessAsync(IChannel channel, BasicDeliverEventArgs args, CancellationToken cancellationToken)
    {
        try
        {
            await HandleAsync(args.Body, args.BasicProperties, cancellationToken);
            await channel.BasicAckAsync(args.DeliveryTag, multiple: false, cancellationToken);
        }
#pragma warning disable CA1031 // Any handler failure must dead-letter the message instead of crashing the consumer.
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
#pragma warning restore CA1031
        {
            await channel.BasicNackAsync(args.DeliveryTag, multiple: false, requeue: false, cancellationToken);
        }
    }
}
