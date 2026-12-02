using AgroLens.Vision.Application.Ports;
using AgroLens.Vision.Application.UseCases;
using AgroLens.Vision.Domain.Analyses;

namespace AgroLens.Vision.Smoke;

internal sealed class ConsoleAnalysisMetrics : IAnalysisMetrics
{
    public void RecordStageDuration(AnalysisFailureStage stage, TimeSpan duration) =>
        Console.WriteLine($"[metric] stage={stage} durationMs={duration.TotalMilliseconds:0.0}");

    public void RecordDetections(IEnumerable<string> classNames) =>
        Console.WriteLine($"[metric] accepted classes={string.Join(",", classNames)}");

    public void RecordOutcome(AnalysisOutcomeKind kind) =>
        Console.WriteLine($"[metric] outcome={kind}");
}
