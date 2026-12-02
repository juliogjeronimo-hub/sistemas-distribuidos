namespace AgroLens.Vision.Infrastructure.Data;

internal sealed class InboxMessageEntity
{
    public Guid MessageId { get; init; }
    public string Consumer { get; init; } = null!;
    public DateTimeOffset ProcessedAt { get; init; }
}
