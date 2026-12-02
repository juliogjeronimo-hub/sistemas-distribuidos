using AgroLens.BuildingBlocks.Messaging.Inbox;
using AgroLens.Images.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AgroLens.Images.Infrastructure.Inbox;

internal sealed class ImagesInboxStore(ImagesDbContext context) : IInboxStore
{
    public async Task<bool> HasProcessedAsync(Guid messageId, string consumer, CancellationToken cancellationToken)
    {
        return await context.InboxMessages
            .AnyAsync(m => m.MessageId == messageId && m.Consumer == consumer, cancellationToken);
    }

    public Task MarkProcessedAsync(InboxMessage message, CancellationToken cancellationToken)
    {
        context.InboxMessages.Add(new InboxMessageEntity
        {
            MessageId = message.MessageId,
            Consumer = message.Consumer,
            ProcessedAt = message.ProcessedAt
        });

        return Task.CompletedTask;
    }
}
