using System.Text.Json;
using AgroLens.BuildingBlocks.Contracts;
using AgroLens.Vision.Domain.Analyses;
using AgroLens.Vision.Infrastructure.Messaging;
using Microsoft.EntityFrameworkCore;
using RabbitMQ.Client;
using Xunit;

namespace AgroLens.Vision.IntegrationTests;

[Collection(VisionContainersGroup.Name)]
public sealed class BrokerDeliveryTests(VisionContainersFixture containers)
{
    private const string Queue = ImageUploadedTopology.QueueName;
    private const string DeadLetterQueue = Queue + ".dlq";
    private const string ProbeQueue = "probe.vision-results";
    private static readonly TimeSpan RetryChainTimeout = TimeSpan.FromSeconds(120);
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(60);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task Redelivery_CrashAfterCommitBeforeAck_AcksWithoutRunningEngineAgain()
    {
        await using var environment = await VisionTestEnvironment.CreateAsync(containers, withBroker: true);
        await using var broker = await BrokerClient.ConnectAsync(environment.Rabbit!);
        var messageId = Guid.CreateVersion7();
        var imageId = Guid.CreateVersion7();
        await broker.PublishImageUploadedAsync(messageId, imageId);

        var first = await broker.ProcessOneAsync(Queue, environment.ProcessDeliveryAsync, acknowledge: false);
        Assert.False(first.Redelivered);
        Assert.Equal(MessageDispositionKind.Acked, first.Disposition.Kind);
        Assert.Equal(1, await environment.CountAnalysesAsync(imageId));

        var second = await broker.ProcessOneAsync(Queue, environment.ProcessDeliveryAsync, acknowledge: true);

        Assert.True(second.Redelivered);
        Assert.Equal(MessageDispositionKind.Acked, second.Disposition.Kind);
        Assert.Equal(1, environment.Engine.DetectCalls);
        Assert.Equal(1, await environment.CountAnalysesAsync(imageId));
        Assert.Equal(1, await environment.CountInboxAsync(messageId));
        Assert.Equal(1, await CountStartedAsync(environment));
        Assert.Equal(1, await CountFinalAsync(environment));
        await Eventually.UntilAsync(() => broker.CountAsync(Queue), count => count == 0, DefaultTimeout, "main queue drained");
    }

    [Fact]
    public async Task Redelivery_CrashBeforeCommit_ReprocessesAndPersistsOnce()
    {
        await using var environment = await VisionTestEnvironment.CreateAsync(containers, withBroker: true);
        await using var broker = await BrokerClient.ConnectAsync(environment.Rabbit!);
        var messageId = Guid.CreateVersion7();
        var imageId = Guid.CreateVersion7();
        await broker.PublishImageUploadedAsync(messageId, imageId);
        environment.Faults.FailNext(1);

        var first = await broker.ProcessOneAsync(Queue, environment.ProcessDeliveryAsync, acknowledge: false);
        Assert.False(first.Redelivered);
        Assert.Equal(0, await environment.CountAnalysesAsync());
        Assert.Equal(0, await environment.CountInboxAsync());
        Assert.Equal(0, await environment.CountOutboxAsync());

        var second = await broker.ProcessOneAsync(Queue, environment.ProcessDeliveryAsync, acknowledge: true);

        Assert.True(second.Redelivered);
        Assert.Equal(MessageDispositionKind.Acked, second.Disposition.Kind);
        // The injected failure hits the Started commit, which runs before the engine, so the engine runs once in total.
        Assert.Equal(1, environment.Engine.DetectCalls);
        Assert.Equal(1, await environment.CountAnalysesAsync(imageId));
        Assert.Equal(1, await environment.CountInboxAsync(messageId));
        Assert.Equal(1, await CountStartedAsync(environment));
        Assert.Equal(1, await CountFinalAsync(environment));
        await AssertStartedThenFinalAsync(environment, nameof(ImageAnalyzedV1));
    }

    [Fact]
    public async Task Consumer_MessageWithoutMessageId_GoesStraightToDeadLetterQueue()
    {
        await using var environment = await VisionTestEnvironment.CreateAsync(containers, withBroker: true);
        await using var broker = await BrokerClient.ConnectAsync(environment.Rabbit!);
        var consumer = environment.CreateConsumer();
        await consumer.StartAsync(CancellationToken.None);

        try
        {
            var properties = new BasicProperties { CorrelationId = "correlation-1", Type = nameof(ImageUploadedV1) };
            await broker.PublishAsync(properties, "{}"u8.ToArray());

            await Eventually.UntilAsync(() => broker.CountAsync(DeadLetterQueue), count => count == 1, DefaultTimeout, "malformed message in DLQ");
        }
        finally
        {
            await consumer.StopAsync(CancellationToken.None);
        }

        Assert.Equal(0, environment.Engine.DetectCalls);
        Assert.Equal(0, await environment.CountAnalysesAsync());
    }

    [Fact]
    public async Task Consumer_TransientFailureOnEveryExecution_RunsFourTimesThenFailsAndDeadLetters()
    {
        await using var environment = await VisionTestEnvironment.CreateAsync(containers, withBroker: true);
        await using var broker = await BrokerClient.ConnectAsync(environment.Rabbit!);
        environment.Engine.DetectBehavior = ScriptedEngine.TransientDetectionFailure;
        var consumer = environment.CreateConsumer();
        await consumer.StartAsync(CancellationToken.None);
        var imageId = Guid.CreateVersion7();

        try
        {
            await broker.PublishImageUploadedAsync(Guid.CreateVersion7(), imageId);

            await Eventually.UntilAsync(() => broker.CountAsync(DeadLetterQueue), count => count == 1, RetryChainTimeout, "message in DLQ after retries");
        }
        finally
        {
            await consumer.StopAsync(CancellationToken.None);
        }

        Assert.Equal(4, environment.Engine.DetectCalls);
        var analysis = await environment.WithContextAsync(context => context.Analyses.SingleAsync(a => a.ImageId == imageId));
        Assert.Equal(AnalysisStatus.Failed, analysis.Status);
        Assert.Equal(AnalysisFailureStage.Detect, analysis.FailureStage);
        Assert.Equal(1, await environment.CountOutboxAsync(nameof(ImageAnalysisFailedV1)));
        Assert.Equal(1, await CountFinalAsync(environment));
        Assert.Equal(1, await CountStartedAsync(environment));

        var deadLettered = await broker.GetAsync(DeadLetterQueue);
        Assert.NotNull(deadLettered);
        Assert.Equal(3, Convert.ToInt32(deadLettered.BasicProperties.Headers![ImageUploadedTopology.RetryCountHeader], System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(0u, await broker.CountAsync(Queue));
        for (var index = 0; index < 3; index++)
        {
            Assert.Equal(0u, await broker.CountAsync(ImageUploadedTopology.RetryQueueFor(index)));
        }
    }

    [Fact]
    public async Task Consumer_InfrastructureFailureOnEveryExecution_DeadLettersWithoutFailedEventAndImageStaysPending()
    {
        await using var environment = await VisionTestEnvironment.CreateAsync(containers, withBroker: true);
        await using var broker = await BrokerClient.ConnectAsync(environment.Rabbit!);
        environment.Faults.FailAlways();
        var consumer = environment.CreateConsumer();
        await consumer.StartAsync(CancellationToken.None);
        var imageId = Guid.CreateVersion7();

        try
        {
            await broker.PublishImageUploadedAsync(Guid.CreateVersion7(), imageId);

            await Eventually.UntilAsync(() => broker.CountAsync(DeadLetterQueue), count => count == 1, RetryChainTimeout, "message in DLQ after retries");
        }
        finally
        {
            await consumer.StopAsync(CancellationToken.None);
        }

        // Attempt 0 fails at the Started commit before the engine runs; attempts 1 to 3 run the engine.
        Assert.Equal(3, environment.Engine.DetectCalls);
        Assert.Equal(0, await environment.CountAnalysesAsync(imageId));
        Assert.Equal(0, await environment.CountInboxAsync());
        Assert.Equal(0, await environment.CountOutboxAsync());
    }

    [Fact]
    public async Task Pipeline_DuplicatePublishedMessage_ProducesOneAnalysisAndOneEffectiveEventPerImage()
    {
        await using var environment = await VisionTestEnvironment.CreateAsync(containers, withBroker: true);
        await using var broker = await BrokerClient.ConnectAsync(environment.Rabbit!);
        await broker.BindProbeQueueAsync(ProbeQueue, "vision.image-analyzed.v1");
        var consumer = environment.CreateConsumer();
        var publisher = environment.CreateOutboxPublisher();
        await consumer.StartAsync(CancellationToken.None);
        await publisher.StartAsync(CancellationToken.None);

        var duplicatedMessageId = Guid.CreateVersion7();
        var duplicatedImageId = Guid.CreateVersion7();
        var sentinelImageId = Guid.CreateVersion7();

        try
        {
            await broker.PublishImageUploadedAsync(duplicatedMessageId, duplicatedImageId, "correlation-dup");
            await broker.PublishImageUploadedAsync(duplicatedMessageId, duplicatedImageId, "correlation-dup");
            await broker.PublishImageUploadedAsync(Guid.CreateVersion7(), sentinelImageId);

            await Eventually.UntilAsync(
                async () => (await environment.CountAnalysesAsync(), await environment.CountUnpublishedOutboxAsync()),
                state => state is { Item1: 2, Item2: 0 },
                DefaultTimeout,
                "both analyses recorded and outbox published");
            await Eventually.UntilAsync(() => broker.CountAsync(ProbeQueue), count => count >= 2, DefaultTimeout, "events on the broker");
        }
        finally
        {
            await consumer.StopAsync(CancellationToken.None);
            await publisher.StopAsync(CancellationToken.None);
        }

        Assert.Equal(2, environment.Engine.DetectCalls);
        Assert.Equal(1, await environment.CountAnalysesAsync(duplicatedImageId));
        Assert.Equal(2, await environment.CountInboxAsync());
        Assert.Equal(2, await CountStartedAsync(environment));
        Assert.Equal(2, await CountFinalAsync(environment));
        Assert.Equal(2u, await broker.CountAsync(ProbeQueue));

        var imageIds = new List<Guid>();
        for (var index = 0; index < 2; index++)
        {
            var message = await broker.GetAsync(ProbeQueue);
            Assert.NotNull(message);
            Assert.Equal(nameof(ImageAnalyzedV1), message.BasicProperties.Type);
            Assert.True(Guid.TryParse(message.BasicProperties.MessageId, out _));
            imageIds.Add(JsonSerializer.Deserialize<ImageAnalyzedV1>(message.Body.Span, JsonOptions)!.ImageId);
        }

        Assert.Contains(duplicatedImageId, imageIds);
        Assert.Contains(sentinelImageId, imageIds);
    }

    private static Task<int> CountStartedAsync(VisionTestEnvironment environment) =>
        environment.CountOutboxAsync(nameof(ImageProcessingStartedV1));

    private static Task<int> CountFinalAsync(VisionTestEnvironment environment) =>
        environment.WithContextAsync(context =>
            context.OutboxMessages.CountAsync(m => m.Type == nameof(ImageAnalyzedV1) || m.Type == nameof(ImageAnalysisFailedV1)));

    private static async Task AssertStartedThenFinalAsync(VisionTestEnvironment environment, string finalType)
    {
        var types = await environment.WithContextAsync(context =>
            context.OutboxMessages.OrderBy(m => m.OccurredAt).Select(m => m.Type).ToListAsync());

        Assert.Equal([nameof(ImageProcessingStartedV1), finalType], types);
    }
}
