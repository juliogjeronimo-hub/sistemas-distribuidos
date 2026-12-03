using AgroLens.BuildingBlocks.Messaging.Inbox;
using AgroLens.BuildingBlocks.Messaging.Outbox;
using AgroLens.Vision.Application.Ports;
using AgroLens.Vision.Domain.Analyses;
using AgroLens.Vision.Domain.Common;

namespace AgroLens.Vision.Application.UnitTests;

internal sealed class InMemoryAnalysisRepository : IAnalysisRepository
{
    public List<Analysis> Analyses { get; } = [];

    public Task<bool> ExistsForImageAsync(Guid imageId, CancellationToken cancellationToken) =>
        Task.FromResult(Analyses.Any(analysis => analysis.ImageId == imageId));

    public Task AddAsync(Analysis analysis, CancellationToken cancellationToken)
    {
        Analyses.Add(analysis);
        return Task.CompletedTask;
    }
}

internal sealed class InMemoryInboxStore : IInboxStore
{
    public List<InboxMessage> Messages { get; } = [];

    public Task<bool> HasProcessedAsync(Guid messageId, string consumer, CancellationToken cancellationToken) =>
        Task.FromResult(Messages.Any(message => message.MessageId == messageId && message.Consumer == consumer));

    public Task MarkProcessedAsync(InboxMessage message, CancellationToken cancellationToken)
    {
        Messages.Add(message);
        return Task.CompletedTask;
    }
}

internal sealed class InMemoryOutbox : IOutboxWriter
{
    public List<OutboxMessage> Messages { get; } = [];

    public Task AddAsync(OutboxMessage message, CancellationToken cancellationToken)
    {
        Messages.Add(message);
        return Task.CompletedTask;
    }
}

/// <summary>
/// Records the staged state of every store at each commit, so tests can assert that the analysis,
/// inbox and outbox writes were all pending together when the single commit happened.
/// </summary>
internal sealed class RecordingUnitOfWork(
    InMemoryAnalysisRepository analyses,
    InMemoryInboxStore inbox,
    InMemoryOutbox outbox) : IUnitOfWork
{
    public Func<int, Result> Behavior { get; set; } = _ => Result.Success();

    public List<(int Analyses, int Inbox, int Outbox)> Commits { get; } = [];

    public Task<Result> CommitAsync(CancellationToken cancellationToken)
    {
        Commits.Add((analyses.Analyses.Count, inbox.Messages.Count, outbox.Messages.Count));
        return Task.FromResult(Behavior(Commits.Count));
    }
}
