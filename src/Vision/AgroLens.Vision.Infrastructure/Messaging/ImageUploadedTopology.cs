using AgroLens.BuildingBlocks.Contracts;
using AgroLens.BuildingBlocks.Messaging.RabbitMq;
using RabbitMQ.Client;

namespace AgroLens.Vision.Infrastructure.Messaging;

internal static class ImageUploadedTopology
{
    public const string QueueName = "vision.image-uploaded.v1";

    public const string RetryCountHeader = "x-retry-count";

    private static readonly TimeSpan[] RetryDelays =
    [
        TimeSpan.FromSeconds(1),
        TimeSpan.FromSeconds(5),
        TimeSpan.FromSeconds(25),
    ];

    public static string RetryQueueFor(int retryIndex)
    {
        var delay = RetryDelays[Math.Clamp(retryIndex, 0, RetryDelays.Length - 1)];
        return $"{QueueName}.retry.{(int)delay.TotalSeconds}s";
    }

    // One queue per delay: per-message TTL would only expire at the head of a queue, so a 25 s
    // message could hold back a 1 s one.
    public static async Task DeclareAsync(IChannel channel, CancellationToken cancellationToken)
    {
        await RabbitMqTopology.DeclareConsumerQueueAsync(
            channel,
            QueueName,
            ImageUploadedV1.RoutingKey,
            cancellationToken);

        for (var index = 0; index < RetryDelays.Length; index++)
        {
            var arguments = new Dictionary<string, object?>
            {
                ["x-queue-type"] = "quorum",
                ["x-message-ttl"] = (int)RetryDelays[index].TotalMilliseconds,
                ["x-dead-letter-exchange"] = string.Empty,
                ["x-dead-letter-routing-key"] = QueueName,
            };

            await channel.QueueDeclareAsync(
                RetryQueueFor(index),
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: arguments,
                cancellationToken: cancellationToken);
        }
    }
}
