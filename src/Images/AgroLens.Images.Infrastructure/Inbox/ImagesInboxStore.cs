using AgroLens.BuildingBlocks.Messaging.Inbox;
using AgroLens.Images.Infrastructure.Data;

namespace AgroLens.Images.Infrastructure.Inbox;

internal sealed class ImagesInboxStore(ImagesDbContext context) : IInboxStore
{
    public async Task<bool> HasProcessedAsync(Guid messageId, string consumer, CancellationToken cancellationToken)
    {
        return await context.InboxMessages
            .AnyAsync(m => m.MessageId == messageId && m.Consumer == consumer, cancellationToken);
    }

    public async Task MarkProcessedAsync(InboxMessage message, CancellationToken cancellationToken)
    {
        var entity = new InboxMessageEntity
        {
            MessageId = message.MessageId,
            Consumer = message.Consumer,
            ProcessedAt = DateTimeOffset.UtcNow
        };

        context.InboxMessages.Add(entity);
        await context.SaveChangesAsync(cancellationToken);
    }
}
