using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using AgroLens.BuildingBlocks.Contracts;
using RabbitMQ.Client;

namespace AgroLens.BuildingBlocks.Messaging.RabbitMq;

public static class RabbitMqEnvelope
{
    public const string VersionHeader = "Version";
    public const string OccurredAtHeader = "OccurredAt";
    public const string CausationIdHeader = "CausationId";

    public static BasicProperties ToBasicProperties(EventEnvelope envelope)
    {
        ArgumentNullException.ThrowIfNull(envelope);

        return new BasicProperties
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
                [OccurredAtHeader] = envelope.OccurredAt.UtcDateTime.ToString("O", CultureInfo.InvariantCulture),
                [CausationIdHeader] = envelope.CausationId,
                [VersionHeader] = envelope.Version,
            },
        };
    }

    public static bool TryRead(IReadOnlyBasicProperties properties, [NotNullWhen(true)] out EventEnvelope? envelope)
    {
        ArgumentNullException.ThrowIfNull(properties);
        envelope = null;

        if (!Guid.TryParse(properties.MessageId, out var messageId) || messageId == Guid.Empty)
        {
            return false;
        }

        var correlationId = properties.CorrelationId;
        var type = properties.Type;
        var producer = properties.AppId;
        if (string.IsNullOrWhiteSpace(correlationId) || string.IsNullOrWhiteSpace(type) || string.IsNullOrWhiteSpace(producer))
        {
            return false;
        }

        var headers = properties.Headers;
        var version = ReadVersion(headers);
        if (version is null)
        {
            return false;
        }

        var occurredAtText = ReadString(headers, OccurredAtHeader);
        if (!DateTimeOffset.TryParse(
                occurredAtText,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal,
                out var occurredAt))
        {
            return false;
        }

        envelope = new EventEnvelope
        {
            MessageId = messageId,
            OccurredAt = occurredAt,
            CorrelationId = correlationId,
            CausationId = ReadString(headers, CausationIdHeader),
            Type = type,
            Version = version.Value,
            Producer = producer,
        };
        return true;
    }

    private static int? ReadVersion(IDictionary<string, object?>? headers)
    {
        if (headers is null || !headers.TryGetValue(VersionHeader, out var value))
        {
            return null;
        }

        return value switch
        {
            int version => version,
            long version when version is >= int.MinValue and <= int.MaxValue => (int)version,
            _ => null,
        };
    }

    // Header strings can come back as byte[] depending on the AMQP field type, so both shapes are accepted.
    private static string? ReadString(IDictionary<string, object?>? headers, string key)
    {
        if (headers is null || !headers.TryGetValue(key, out var value))
        {
            return null;
        }

        return value switch
        {
            string text => text,
            byte[] bytes => Encoding.UTF8.GetString(bytes),
            _ => null,
        };
    }
}
