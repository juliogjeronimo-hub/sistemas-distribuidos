using AgroLens.Vision.Application.Abstractions;
using AgroLens.Vision.Application.Ports;
using AgroLens.Vision.Application.UseCases;
using AgroLens.Vision.Domain.Common;

namespace AgroLens.Vision.Application.Decorators;

internal sealed class AnalyzeImageMetricsDecorator(
    ICommandHandler<AnalyzeImageCommand, AnalysisOutcome> inner,
    IAnalysisMetrics metrics)
    : ICommandHandler<AnalyzeImageCommand, AnalysisOutcome>
{
    public async Task<Result<AnalysisOutcome>> HandleAsync(AnalyzeImageCommand command, CancellationToken ct = default)
    {
        var result = await inner.HandleAsync(command, ct);

        if (result.IsSuccess)
        {
            metrics.RecordOutcome(result.Value.Kind);
        }

        return result;
    }
}
