using System.Text.Json;
using AgroLens.BuildingBlocks.Contracts;
using AgroLens.BuildingBlocks.Messaging.RabbitMq;
using AgroLens.Vision.Infrastructure.Messaging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace AgroLens.Vision.IntegrationTests;

internal sealed record DeliveryResult(bool Redelivered, MessageDisposition Disposition);

internal sealed class BrokerClient : IAsyncDisposable
{
    private static readonly TimeSpan DeliveryTimeout = TimeSpan.FromSeconds(30);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly RabbitMqOptions options;
    private readonly IConnection connection;
    private readonly IChannel channel;

    private BrokerClient(RabbitMqOptions options, IConnection connection, IChannel channel)
    {
        this.options = options;
        this.connection = connection;
        this.channel = channel;
    }

    public static async Task<BrokerClient> ConnectAsync(RabbitMqOptions options)
    {
        var connection = await OpenConnectionAsync(options);
        var channel = await connection.CreateChannelAsync();
        await ImageUploadedTopology.DeclareAsync(channel, CancellationToken.None);
        return new BrokerClient(options, connection, channel);
    }

    public async Task PublishImageUploadedAsync(Guid messageId, Guid imageId, string correlationId = "correlation-1")
    {
        var envelope = new EventEnvelope
        {
            MessageId = messageId,
            OccurredAt = DateTimeOffset.UtcNow,
            CorrelationId = correlationId,
            Type = nameof(ImageUploadedV1),
            Version = 1,
            Producer = "images",
        };
        var body = JsonSerializer.SerializeToUtf8Bytes(
            new ImageUploadedV1(imageId, "images/photo.jpg", "image/jpeg", DateTimeOffset.UtcNow, "sha256"),
            JsonOptions);

        await PublishAsync(RabbitMqEnvelope.ToBasicProperties(envelope), body);
    }

    public Task PublishAsync(BasicProperties properties, byte[] body) =>
        channel.BasicPublishAsync(
            RabbitMqTopology.EventsExchange,
            ImageUploadedV1.RoutingKey,
            mandatory: true,
            basicProperties: properties,
            body: body).AsTask();

    public async Task BindProbeQueueAsync(string queue, string routingKey)
    {
        await channel.QueueDeclareAsync(queue, durable: true, exclusive: false, autoDelete: false);
        await channel.QueueBindAsync(queue, RabbitMqTopology.EventsExchange, routingKey);
    }

    public async Task<uint> CountAsync(string queue) =>
        (await channel.QueueDeclarePassiveAsync(queue)).MessageCount;

    public Task<BasicGetResult?> GetAsync(string queue) => channel.BasicGetAsync(queue, autoAck: true);

    public async Task<DeliveryResult> ProcessOneAsync(
        string queue,
        Func<ReadOnlyMemory<byte>, IReadOnlyBasicProperties, Task<MessageDisposition>> process,
        bool acknowledge)
    {
        await using var consumerConnection = await OpenConnectionAsync(options);
        await using var consumerChannel = await consumerConnection.CreateChannelAsync();
        await consumerChannel.BasicQosAsync(0, 1, global: false);

        var completed = new TaskCompletionSource<DeliveryResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var consumer = new AsyncEventingBasicConsumer(consumerChannel);
        consumer.ReceivedAsync += async (_, args) =>
        {
            try
            {
                var disposition = await process(args.Body, args.BasicProperties);
                if (acknowledge)
                {
                    await consumerChannel.BasicAckAsync(args.DeliveryTag, multiple: false);
                }

                completed.TrySetResult(new DeliveryResult(args.Redelivered, disposition));
            }
#pragma warning disable CA1031 // The failure is forwarded to the awaiting test.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                completed.TrySetException(ex);
            }
        };

        await consumerChannel.BasicConsumeAsync(queue, autoAck: false, consumer);
        return await completed.Task.WaitAsync(DeliveryTimeout);
    }

    public async ValueTask DisposeAsync()
    {
        await channel.DisposeAsync();
        await connection.DisposeAsync();
    }

    private static Task<IConnection> OpenConnectionAsync(RabbitMqOptions options) =>
        new ConnectionFactory
        {
            HostName = options.Host,
            Port = options.Port,
            VirtualHost = options.VirtualHost,
            UserName = options.Username,
            Password = options.Password,
        }.CreateConnectionAsync();
}
