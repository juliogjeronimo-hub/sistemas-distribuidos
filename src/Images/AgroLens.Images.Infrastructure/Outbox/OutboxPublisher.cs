using System.Text.Json;
using AgroLens.BuildingBlocks.Contracts;
using AgroLens.BuildingBlocks.Messaging;
using AgroLens.Images.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AgroLens.Images.Infrastructure.Outbox;

internal sealed partial class OutboxPublisher(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    ILogger<OutboxPublisher> logger) : BackgroundService
{
    private const int BatchSize = 50;
    private const int MaxErrorLength = 1000;
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan MaxBackoff = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var delay = PollInterval;

        while (!stoppingToken.IsCancellationRequested)
        {
            var failed = false;
            var published = 0;

            try
            {
                (published, failed) = await PublishBatchAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                failed = true;
                LogBatchFailed(logger, ex);
            }

            delay = failed ? TimeSpan.FromTicks(Math.Min(delay.Ticks * 2, MaxBackoff.Ticks)) : PollInterval;

            if (!failed && published == BatchSize)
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

    private async Task<(int Published, bool Failed)> PublishBatchAsync(CancellationToken ct)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ImagesDbContext>();
        var eventBus = scope.ServiceProvider.GetRequiredService<IEventBus>();

        await using var transaction = await context.Database.BeginTransactionAsync(ct);

        var batch = await context.OutboxMessages
            .FromSql($"""
                SELECT * FROM outbox_messages
                WHERE processed_at IS NULL
                ORDER BY occurred_at
                LIMIT {BatchSize}
                FOR UPDATE SKIP LOCKED
                """)
            .ToListAsync(ct);

        var published = 0;
        var failed = false;

        foreach (var message in batch)
        {
            try
            {
                await PublishAsync(eventBus, message, ct);
                message.ProcessedAt = timeProvider.GetUtcNow();
                message.LastError = null;
                published++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                message.Attempts++;
                message.LastError = Truncate(ex.Message);
                failed = true;
                LogPublishFailed(logger, ex, message.Id, message.Attempts);
                break;
            }
        }

        await context.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return (published, failed);
    }

    private static Task PublishAsync(IEventBus eventBus, OutboxMessageEntity message, CancellationToken ct)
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

        if (message.Type != nameof(ImageUploadedV1))
        {
            throw new InvalidOperationException($"Unsupported outbox message type '{message.Type}'.");
        }

        var payload = JsonSerializer.Deserialize<ImageUploadedV1>(message.Payload)
            ?? throw new InvalidOperationException($"Outbox message {message.Id} has an empty payload.");

        return eventBus.PublishAsync(envelope, payload, ct);
    }

    private static string Truncate(string value) =>
        value.Length <= MaxErrorLength ? value : value[..MaxErrorLength];

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Failed to publish outbox message {MessageId} (attempt {Attempts})")]
    private static partial void LogPublishFailed(ILogger logger, Exception exception, Guid messageId, int attempts);

    [LoggerMessage(Level = LogLevel.Error, Message = "Outbox batch failed; retrying with backoff")]
    private static partial void LogBatchFailed(ILogger logger, Exception exception);
}
