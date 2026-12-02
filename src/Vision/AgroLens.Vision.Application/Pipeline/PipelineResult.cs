using System.Diagnostics.CodeAnalysis;
using AgroLens.Vision.Application.Ports;
using AgroLens.Vision.Domain.Analyses;
using AgroLens.Vision.Domain.Common;

namespace AgroLens.Vision.Application.Pipeline;

public sealed record StageFailure(AnalysisFailureStage Stage, Error Error)
{
    public string Reason => string.IsNullOrWhiteSpace(Error.Message) ? Error.Code : Error.Message;

    public bool IsPermanent => AnalysisErrors.IsPermanent(Error);
}

public sealed record PipelineOutput(
    IReadOnlyList<Detection> Detections,
    ModelInfo Model,
    long DetectDurationMs,
    TextRecognition? Ocr);

public sealed class PipelineResult
{
    private PipelineResult(PipelineOutput? output, StageFailure? failure)
    {
        Output = output;
        Failure = failure;
    }

    public PipelineOutput? Output { get; }

    public StageFailure? Failure { get; }

    [MemberNotNullWhen(true, nameof(Output))]
    [MemberNotNullWhen(false, nameof(Failure))]
    public bool IsSuccess => Output is not null;

    public static PipelineResult Succeeded(PipelineOutput output) => new(output, null);

    public static PipelineResult Failed(StageFailure failure) => new(null, failure);
}
