using System.Diagnostics;
using System.Diagnostics.Metrics;
using AgroLens.Vision.Application.Ports;
using AgroLens.Vision.Application.UseCases;
using AgroLens.Vision.Domain.Analyses;
using AgroLens.Vision.Infrastructure.Messaging;

namespace AgroLens.Vision.Infrastructure.Observability;

internal sealed class VisionMetrics : IAnalysisMetrics, IDisposable
{
    private readonly Meter _meter = new(VisionTelemetry.MeterName);
    private readonly Histogram<double> _stageDuration;
    private readonly Counter<long> _analyses;
    private readonly Counter<long> _detections;
    private readonly Counter<long> _messages;
    private long _outboxPending;

    public VisionMetrics()
    {
        _stageDuration = _meter.CreateHistogram<double>("vision_analysis_duration", unit: "s", description: "Duration of each analysis stage.");
        _analyses = _meter.CreateCounter<long>("vision_analyses", description: "Analysis attempts by result.");
        _detections = _meter.CreateCounter<long>("vision_detections", description: "Accepted detections by class.");
        _messages = _meter.CreateCounter<long>("vision_messages", description: "Consumed messages by disposition.");
        _meter.CreateObservableGauge("outbox_pending", () => Interlocked.Read(ref _outboxPending), description: "Outbox messages not yet published.");
    }

    public void RecordStageDuration(AnalysisFailureStage stage, TimeSpan duration) =>
        _stageDuration.Record(duration.TotalSeconds, new KeyValuePair<string, object?>("stage", stage.ToString().ToLowerInvariant()));

    public void RecordDetections(IEnumerable<string> classNames)
    {
        ArgumentNullException.ThrowIfNull(classNames);

        foreach (var className in classNames)
        {
            _detections.Add(1, new KeyValuePair<string, object?>("class", className));
        }
    }

    public void RecordOutcome(AnalysisOutcomeKind kind)
    {
        _analyses.Add(1, new KeyValuePair<string, object?>("result", ToLabel(kind)));
    }

    public void RecordMessage(MessageDispositionKind kind) =>
        _messages.Add(1, new KeyValuePair<string, object?>("disposition", kind.ToString().ToLowerInvariant()));

    public void SetOutboxPending(long pending) => Interlocked.Exchange(ref _outboxPending, pending);

    public void Dispose() => _meter.Dispose();

    private static string ToLabel(AnalysisOutcomeKind kind) => kind switch
    {
        AnalysisOutcomeKind.Completed => "completed",
        AnalysisOutcomeKind.Failed => "failed",
        AnalysisOutcomeKind.RetryRequested => "retry",
        AnalysisOutcomeKind.RetriesExhausted => "exhausted",
        _ => throw new UnreachableException($"Unknown outcome kind {kind}."),
    };
}
