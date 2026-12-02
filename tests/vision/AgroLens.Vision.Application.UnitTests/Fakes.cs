using AgroLens.Vision.Application.Ports;
using AgroLens.Vision.Application.UseCases;
using AgroLens.Vision.Domain.Analyses;
using AgroLens.Vision.Domain.Common;

namespace AgroLens.Vision.Application.UnitTests;

internal sealed class FakeFileReader : IImageFileReader
{
    public int Calls { get; private set; }

    public Func<Result<Stream>> Behavior { get; set; } = () => Result.Success<Stream>(new MemoryStream([1, 2, 3]));

    public Task<Result<Stream>> OpenReadAsync(string storageKey, CancellationToken cancellationToken)
    {
        Calls++;
        return Task.FromResult(Behavior());
    }
}

internal sealed class FakeDecodeVerifier : IImageDecodeVerifier
{
    public int Calls { get; private set; }

    public Func<Result> Behavior { get; set; } = Result.Success;

    public Task<Result> VerifyAsync(Stream imageContent, CancellationToken cancellationToken)
    {
        Calls++;
        return Task.FromResult(Behavior());
    }
}

internal sealed class FakeDetector : IObjectDetector
{
    public int Calls { get; private set; }

    public ModelInfo Model { get; } = new("yolov8n", "8.3.0");

    public Func<CancellationToken, Task<Result<IReadOnlyList<RawDetection>>>> Behavior { get; set; } =
        _ => Task.FromResult(Result.Success<IReadOnlyList<RawDetection>>([]));

    public Task<Result<IReadOnlyList<RawDetection>>> DetectAsync(Stream imageContent, CancellationToken cancellationToken)
    {
        Calls++;
        return Behavior(cancellationToken);
    }
}

internal sealed class FakeRecognizer : ITextRecognizer
{
    public int Calls { get; private set; }

    public Func<Result<TextRecognition>> Behavior { get; set; } =
        () => Result.Success(new TextRecognition(string.Empty, "por+eng", 12));

    public Task<Result<TextRecognition>> RecognizeAsync(Stream imageContent, CancellationToken cancellationToken)
    {
        Calls++;
        return Task.FromResult(Behavior());
    }
}

internal sealed class RecordingMetrics : IAnalysisMetrics
{
    public List<AnalysisFailureStage> Stages { get; } = [];

    public List<string> DetectedClasses { get; } = [];

    public List<AnalysisOutcomeKind> Outcomes { get; } = [];

    public void RecordStageDuration(AnalysisFailureStage stage, TimeSpan duration) => Stages.Add(stage);

    public void RecordDetections(IEnumerable<string> classNames) => DetectedClasses.AddRange(classNames);

    public void RecordOutcome(AnalysisOutcomeKind kind) => Outcomes.Add(kind);
}
