using System.Text.Json;
using AgroLens.BuildingBlocks.Messaging.Outbox;
using AgroLens.Vision.Infrastructure.Data;

namespace AgroLens.Vision.Infrastructure.Outbox;

internal sealed class OutboxWriter(VisionDbContext context) : IOutboxWriter
{
    public async Task AddAsync(OutboxMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);

        var headers = new OutboxHeaders(message.CorrelationId, message.CausationId, message.Version, message.Producer);

        await context.OutboxMessages.AddAsync(
            new OutboxMessageEntity
            {
                Id = message.MessageId,
                Type = message.Type,
                Payload = message.Payload,
                Headers = JsonSerializer.Serialize(headers),
                OccurredAt = message.OccurredAt,
            },
            cancellationToken);
    }
}

internal sealed record OutboxHeaders(string CorrelationId, string? CausationId, int Version, string Producer);
