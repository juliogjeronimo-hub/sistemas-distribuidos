using RabbitMQ.Client;

namespace AgroLens.BuildingBlocks.Messaging.RabbitMq;

public static class RabbitMqTopology
{
    public const string EventsExchange = "agrolens.events";

    public static Task DeclareExchangeAsync(IChannel channel, CancellationToken cancellationToken) =>
        channel.ExchangeDeclareAsync(
            EventsExchange,
            ExchangeType.Topic,
            durable: true,
            autoDelete: false,
            cancellationToken: cancellationToken);

    public static async Task DeclareConsumerQueueAsync(
        IChannel channel,
        string queueName,
        string routingKey,
        CancellationToken cancellationToken)
    {
        await DeclareExchangeAsync(channel, cancellationToken);

        var deadLetterQueue = $"{queueName}.dlq";
        var quorum = new Dictionary<string, object?> { ["x-queue-type"] = "quorum" };

        await channel.QueueDeclareAsync(
            deadLetterQueue, durable: true, exclusive: false, autoDelete: false,
            arguments: quorum, cancellationToken: cancellationToken);

        var arguments = new Dictionary<string, object?>
        {
            ["x-queue-type"] = "quorum",
            ["x-dead-letter-exchange"] = string.Empty,
            ["x-dead-letter-routing-key"] = deadLetterQueue,
        };

        await channel.QueueDeclareAsync(
            queueName, durable: true, exclusive: false, autoDelete: false,
            arguments: arguments, cancellationToken: cancellationToken);

        await channel.QueueBindAsync(queueName, EventsExchange, routingKey, cancellationToken: cancellationToken);
    }

    public static string BuildRoutingKey(string producer, string eventType, int version)
    {
        var name = eventType;
        var suffixStart = name.LastIndexOf('V');
        if (suffixStart > 0 && int.TryParse(name.AsSpan(suffixStart + 1), out _))
        {
            name = name[..suffixStart];
        }

        return $"{producer.ToLowerInvariant()}.{ToKebabCase(name)}.v{version}";
    }

    private static string ToKebabCase(string value)
    {
        var builder = new System.Text.StringBuilder(value.Length + 4);
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            if (char.IsUpper(c))
            {
                if (i > 0)
                {
                    builder.Append('-');
                }

                builder.Append(char.ToLowerInvariant(c));
            }
            else
            {
                builder.Append(c);
            }
        }

        return builder.ToString();
    }
}
