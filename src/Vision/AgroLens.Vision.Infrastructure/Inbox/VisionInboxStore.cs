using AgroLens.BuildingBlocks.Messaging.Inbox;
using AgroLens.Vision.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AgroLens.Vision.Infrastructure.Inbox;

internal sealed class VisionInboxStore(VisionDbContext context) : IInboxStore
{
    public Task<bool> HasProcessedAsync(Guid messageId, string consumer, CancellationToken cancellationToken) =>
        context.InboxMessages.AnyAsync(
            entry => entry.MessageId == messageId && entry.Consumer == consumer,
            cancellationToken);

    public async Task MarkProcessedAsync(InboxMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);

        await context.InboxMessages.AddAsync(
            new InboxMessageEntity
            {
                MessageId = message.MessageId,
                Consumer = message.Consumer,
                ProcessedAt = message.ProcessedAt,
            },
            cancellationToken);
    }
}
