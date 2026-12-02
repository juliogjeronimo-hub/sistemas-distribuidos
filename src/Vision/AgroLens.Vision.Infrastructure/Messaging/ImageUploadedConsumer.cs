using AgroLens.BuildingBlocks.Messaging.RabbitMq;
using AgroLens.Vision.Infrastructure.Detection;
using AgroLens.Vision.Infrastructure.Observability;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace AgroLens.Vision.Infrastructure.Messaging;

internal sealed partial class ImageUploadedConsumer(
    RabbitMqConnection connection,
    ImageUploadedMessageProcessor processor,
    ModelLoadState modelState,
    VisionMetrics metrics,
    ILogger<ImageUploadedConsumer> logger) : BackgroundService
{
    private const ushort PrefetchCount = 1;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!modelState.IsLoaded)
        {
            LogModelUnavailable(logger, modelState.Error);
            return;
        }

        var amqp = await connection.GetConnectionAsync(stoppingToken);
        var channelOptions = new CreateChannelOptions(
            publisherConfirmationsEnabled: true,
            publisherConfirmationTrackingEnabled: true);
        await using var channel = await amqp.CreateChannelAsync(channelOptions, stoppingToken);

        await ImageUploadedTopology.DeclareAsync(channel, stoppingToken);
        await channel.BasicQosAsync(0, PrefetchCount, global: false, cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += (_, args) => OnReceivedAsync(channel, args, stoppingToken);
        await channel.BasicConsumeAsync(ImageUploadedTopology.QueueName, autoAck: false, consumer, stoppingToken);

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            LogStopping(logger);
        }
    }

    private async Task OnReceivedAsync(IChannel channel, BasicDeliverEventArgs args, CancellationToken cancellationToken)
    {
        var disposition = await processor.ProcessAsync(args.Body, args.BasicProperties, cancellationToken);
        metrics.RecordMessage(disposition.Kind);

        switch (disposition.Kind)
        {
            case MessageDispositionKind.Acked:
                await channel.BasicAckAsync(args.DeliveryTag, multiple: false, cancellationToken);
                break;
            case MessageDispositionKind.Retried:
                await PublishRetryAsync(channel, args, disposition.RetryCount, cancellationToken);
                await channel.BasicAckAsync(args.DeliveryTag, multiple: false, cancellationToken);
                break;
            default:
                await channel.BasicNackAsync(args.DeliveryTag, multiple: false, requeue: false, cancellationToken);
                break;
        }
    }

    private static async Task PublishRetryAsync(
        IChannel channel,
        BasicDeliverEventArgs args,
        int retryCount,
        CancellationToken cancellationToken)
    {
        var headers = new Dictionary<string, object?>(args.BasicProperties.Headers ?? new Dictionary<string, object?>())
        {
            [ImageUploadedTopology.RetryCountHeader] = retryCount,
        };

        var properties = new BasicProperties(args.BasicProperties) { Headers = headers };

        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: ImageUploadedTopology.RetryQueueFor(retryCount - 1),
            mandatory: true,
            basicProperties: properties,
            body: args.Body,
            cancellationToken: cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Critical, Message = "Consumer not started because the YOLO model is unavailable: {Error}")]
    private static partial void LogModelUnavailable(ILogger logger, string? error);

    [LoggerMessage(Level = LogLevel.Information, Message = "Image consumer stopping")]
    private static partial void LogStopping(ILogger logger);
}
