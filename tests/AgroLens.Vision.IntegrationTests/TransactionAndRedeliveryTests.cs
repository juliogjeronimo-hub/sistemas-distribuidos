using AgroLens.BuildingBlocks.Contracts;
using AgroLens.Vision.Application;
using AgroLens.Vision.Application.Abstractions;
using AgroLens.Vision.Application.Ports;
using AgroLens.Vision.Application.UseCases;
using AgroLens.Vision.Domain.Analyses;
using AgroLens.Vision.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AgroLens.Vision.IntegrationTests;

[Collection(VisionContainersGroup.Name)]
public sealed class TransactionAndRedeliveryTests(VisionContainersFixture containers)
{
    [Fact]
    public async Task Handle_NewImage_PersistsAnalysisDetectionsInboxAndOutboxTogether()
    {
        await using var environment = await VisionTestEnvironment.CreateAsync(containers);
        var command = VisionTestEnvironment.Command();

        var result = await environment.ProcessAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Equal(AnalysisOutcomeKind.Completed, result.Value.Kind);

        var analysis = await environment.WithContextAsync(context =>
            context.Analyses.Include(a => a.Detections).SingleAsync(a => a.ImageId == command.ImageId));
        Assert.Equal(AnalysisStatus.Completed, analysis.Status);
        Assert.Equal(2, analysis.Detections.Count(d => d.ClassName == "cup"));
        Assert.Equal("LOTE 42", analysis.Ocr?.Text);

        Assert.Equal(1, await environment.CountInboxAsync(command.MessageId));
        await AssertStartedThenFinalAsync(environment, nameof(ImageAnalyzedV1));
        var outbox = await environment.WithContextAsync(context =>
            context.OutboxMessages.SingleAsync(m => m.Type == nameof(ImageAnalyzedV1)));
        Assert.Contains(command.MessageId.ToString(), outbox.Headers, StringComparison.Ordinal);
        Assert.Null(outbox.ProcessedAt);
    }

    [Fact]
    public async Task Handle_SameMessageIdTwice_RunsEngineOnceAndKeepsSingleRecords()
    {
        await using var environment = await VisionTestEnvironment.CreateAsync(containers);
        var command = VisionTestEnvironment.Command();

        var first = await environment.ProcessAsync(command);
        var second = await environment.ProcessAsync(command);

        Assert.Equal(AnalysisOutcomeKind.Completed, first.Value.Kind);
        Assert.Equal(AnalysisOutcomeKind.AlreadyProcessed, second.Value.Kind);
        Assert.Equal(1, environment.Engine.DetectCalls);
        Assert.Equal(1, await environment.CountAnalysesAsync(command.ImageId));
        Assert.Equal(1, await environment.CountInboxAsync(command.MessageId));
        Assert.Equal(1, await CountStartedAsync(environment));
        Assert.Equal(1, await CountFinalAsync(environment));
    }

    [Fact]
    public async Task Handle_SecondMessageIdForSameImage_SkipsEngineAndDoesNotDuplicate()
    {
        await using var environment = await VisionTestEnvironment.CreateAsync(containers);
        var imageId = Guid.CreateVersion7();
        var first = VisionTestEnvironment.Command(imageId: imageId);
        var second = VisionTestEnvironment.Command(imageId: imageId);

        var firstResult = await environment.ProcessAsync(first);
        var secondResult = await environment.ProcessAsync(second);

        Assert.Equal(AnalysisOutcomeKind.Completed, firstResult.Value.Kind);
        Assert.Equal(AnalysisOutcomeKind.ImageAlreadyAnalyzed, secondResult.Value.Kind);
        Assert.Equal(1, environment.Engine.DetectCalls);
        Assert.Equal(1, await environment.CountAnalysesAsync(imageId));
        Assert.Equal(1, await CountStartedAsync(environment));
        Assert.Equal(1, await CountFinalAsync(environment));
        Assert.Equal(1, await environment.CountInboxAsync(first.MessageId));
        Assert.Equal(1, await environment.CountInboxAsync(second.MessageId));
    }

    [Fact]
    public async Task RecordOutcome_InboxInsertFails_RollsBackAnalysisAndOutbox()
    {
        await using var environment = await VisionTestEnvironment.CreateAsync(containers);
        var command = VisionTestEnvironment.Command();
        await environment.WithContextAsync(context =>
            context.Database.ExecuteSqlAsync(
                $"INSERT INTO inbox_messages (message_id, consumer, processed_at) VALUES ({command.MessageId}, {VisionConsumers.ImageUploaded}, now())"));

        await using var scope = environment.Provider.CreateAsyncScope();
        var outcome = await AnalyzeAsync(scope.ServiceProvider, command);
        var recorder = scope.ServiceProvider.GetRequiredService<IAnalysisResultRecorder>();

        await Assert.ThrowsAsync<DbUpdateException>(() => recorder.RecordOutcomeAsync(command, outcome, CancellationToken.None));

        Assert.Equal(0, await environment.CountAnalysesAsync());
        Assert.Equal(0, await CountFinalAsync(environment));
        Assert.Equal(1, await environment.CountInboxAsync());
    }

    [Fact]
    public async Task RecordOutcome_ImageAlreadyAnalyzedByConcurrentWriter_ReturnsFailureAndPersistsNothingFromSecondMessage()
    {
        await using var environment = await VisionTestEnvironment.CreateAsync(containers);
        var imageId = Guid.CreateVersion7();
        var winner = VisionTestEnvironment.Command(imageId: imageId);
        var loser = VisionTestEnvironment.Command(imageId: imageId);
        await environment.ProcessAsync(winner);

        await using var scope = environment.Provider.CreateAsyncScope();
        var outcome = await AnalyzeAsync(scope.ServiceProvider, loser);
        var recorder = scope.ServiceProvider.GetRequiredService<IAnalysisResultRecorder>();
        var result = await recorder.RecordOutcomeAsync(loser, outcome, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(AnalysisErrors.ImageAlreadyAnalyzedCode, result.Error.Code);
        Assert.Equal(1, await environment.CountAnalysesAsync(imageId));
        Assert.Equal(1, await CountFinalAsync(environment));
        Assert.Equal(0, await environment.CountInboxAsync(loser.MessageId));
    }

    [Fact]
    public async Task Handle_CrashBeforeCommit_PersistsNothingAndNextExecutionCompletesOnce()
    {
        await using var environment = await VisionTestEnvironment.CreateAsync(containers);
        var command = VisionTestEnvironment.Command();
        environment.Faults.FailNext(1);

        await Assert.ThrowsAsync<InvalidOperationException>(() => environment.ProcessAsync(command));

        Assert.Equal(0, await environment.CountAnalysesAsync());
        Assert.Equal(0, await environment.CountInboxAsync());
        Assert.Equal(0, await environment.CountOutboxAsync());

        var retried = await environment.ProcessAsync(command);

        Assert.Equal(AnalysisOutcomeKind.Completed, retried.Value.Kind);
        // The failure hits the Started commit, which runs before the engine, so the engine runs once in total.
        Assert.Equal(1, environment.Engine.DetectCalls);
        Assert.Equal(1, await environment.CountAnalysesAsync(command.ImageId));
        Assert.Equal(1, await environment.CountInboxAsync(command.MessageId));
        Assert.Equal(1, await CountStartedAsync(environment));
        Assert.Equal(1, await CountFinalAsync(environment));
        await AssertStartedThenFinalAsync(environment, nameof(ImageAnalyzedV1));
    }

    private static async Task<AnalysisOutcome> AnalyzeAsync(IServiceProvider services, ProcessImageUploadedCommand command)
    {
        var analyzer = services.GetRequiredService<ICommandHandler<AnalyzeImageCommand, AnalysisOutcome>>();
        var analysis = await analyzer.HandleAsync(
            new AnalyzeImageCommand(command.MessageId, command.ImageId, command.StorageKey, command.CorrelationId, command.Attempt));
        return analysis.Value;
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
