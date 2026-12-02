using System.Text.Json;
using AgroLens.BuildingBlocks.Contracts;
using AgroLens.BuildingBlocks.Messaging;
using AgroLens.Vision.Infrastructure.Data;
using AgroLens.Vision.Infrastructure.Observability;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AgroLens.Vision.Infrastructure.Outbox;

internal sealed partial class OutboxPublisher(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    VisionMetrics metrics,
    ILogger<OutboxPublisher> logger) : BackgroundService
{
    private const int BatchSize = 50;
    private const int MaxErrorLength = 1000;
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan MaxBackoff = TimeSpan.FromSeconds(30);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var delay = PollInterval;

        while (!stoppingToken.IsCancellationRequested)
        {
            var outcome = await TryPublishBatchAsync(stoppingToken);
            if (stoppingToken.IsCancellationRequested)
            {
                break;
            }

            delay = outcome.Failed ? TimeSpan.FromTicks(Math.Min(delay.Ticks * 2, MaxBackoff.Ticks)) : PollInterval;
            if (!outcome.Failed && outcome.Published == BatchSize)
            {
                continue;
            }

            try
            {
                await Task.Delay(delay, timeProvider, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task<BatchOutcome> TryPublishBatchAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await PublishBatchAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new BatchOutcome(0, false);
        }
#pragma warning disable CA1031 // Any failure (database or broker) must keep the loop alive and retry with backoff.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogBatchFailed(logger, ex);
            return new BatchOutcome(0, true);
        }
    }

    private async Task<BatchOutcome> PublishBatchAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<VisionDbContext>();
        var eventBus = scope.ServiceProvider.GetRequiredService<IEventBus>();

        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        var batch = await context.OutboxMessages
            .FromSql($"""
                SELECT * FROM outbox_messages
                WHERE processed_at IS NULL
                ORDER BY occurred_at
                LIMIT {BatchSize}
                FOR UPDATE SKIP LOCKED
                """)
            .ToListAsync(cancellationToken);

        var published = 0;
        var failed = false;
        foreach (var message in batch)
        {
            try
            {
                await PublishAsync(eventBus, message, cancellationToken);
                message.ProcessedAt = timeProvider.GetUtcNow();
                message.LastError = null;
                published++;
            }
#pragma warning disable CA1031 // A broker failure must be recorded on the message and stop the batch.
            catch (Exception ex) when (ex is not OperationCanceledException)
#pragma warning restore CA1031
            {
                message.Attempts++;
                message.LastError = Truncate(ex.Message);
                failed = true;
                LogPublishFailed(logger, ex, message.Id, message.Attempts);
                break;
            }
        }

        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var pending = await context.OutboxMessages.CountAsync(message => message.ProcessedAt == null, cancellationToken);
        metrics.SetOutboxPending(pending);

        return new BatchOutcome(published, failed);
    }

    private static Task PublishAsync(IEventBus eventBus, OutboxMessageEntity message, CancellationToken cancellationToken)
    {
        var headers = JsonSerializer.Deserialize<OutboxHeaders>(message.Headers)
            ?? throw new InvalidOperationException($"Outbox message {message.Id} has no headers.");

        var envelope = new EventEnvelope
        {
            MessageId = message.Id,
            OccurredAt = message.OccurredAt,
            CorrelationId = headers.CorrelationId,
            CausationId = headers.CausationId,
            Type = message.Type,
            Version = headers.Version,
            Producer = headers.Producer,
        };

        return message.Type switch
        {
            nameof(ImageProcessingStartedV1) => PublishTypedAsync<ImageProcessingStartedV1>(eventBus, envelope, message, cancellationToken),
            nameof(ImageAnalyzedV1) => PublishTypedAsync<ImageAnalyzedV1>(eventBus, envelope, message, cancellationToken),
            nameof(ImageAnalysisFailedV1) => PublishTypedAsync<ImageAnalysisFailedV1>(eventBus, envelope, message, cancellationToken),
            _ => throw new InvalidOperationException($"Unsupported outbox message type '{message.Type}'."),
        };
    }

    private static Task PublishTypedAsync<TEvent>(
        IEventBus eventBus,
        EventEnvelope envelope,
        OutboxMessageEntity message,
        CancellationToken cancellationToken)
        where TEvent : class
    {
        var payload = JsonSerializer.Deserialize<TEvent>(message.Payload, JsonOptions)
            ?? throw new InvalidOperationException($"Outbox message {message.Id} has an empty payload.");

        return eventBus.PublishAsync(envelope, payload, cancellationToken);
    }

    private static string Truncate(string value) =>
        value.Length <= MaxErrorLength ? value : value[..MaxErrorLength];

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to publish outbox message {MessageId} (attempt {Attempts})")]
    private static partial void LogPublishFailed(ILogger logger, Exception exception, Guid messageId, int attempts);

    [LoggerMessage(Level = LogLevel.Error, Message = "Outbox batch failed; retrying with backoff")]
    private static partial void LogBatchFailed(ILogger logger, Exception exception);

    private readonly record struct BatchOutcome(int Published, bool Failed);
}
