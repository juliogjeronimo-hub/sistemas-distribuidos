namespace AgroLens.Vision.Infrastructure.Messaging;

internal enum MessageDispositionKind
{
    Acked = 0,
    Retried,
    DeadLettered,
}

internal readonly record struct MessageDisposition(MessageDispositionKind Kind, int RetryCount = 0)
{
    public static MessageDisposition Ack { get; } = new(MessageDispositionKind.Acked);

    public static MessageDisposition DeadLetter { get; } = new(MessageDispositionKind.DeadLettered);

    public static MessageDisposition Retry(int retryCount) => new(MessageDispositionKind.Retried, retryCount);
}
