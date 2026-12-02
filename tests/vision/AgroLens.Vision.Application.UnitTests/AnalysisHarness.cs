using AgroLens.Vision.Application.Pipeline;
using AgroLens.Vision.Application.UseCases;
using AgroLens.Vision.Domain.Analyses;
using Microsoft.Extensions.Logging.Abstractions;

namespace AgroLens.Vision.Application.UnitTests;

internal sealed class AnalysisHarness
{
    private static readonly string[] TargetClasses = ["potted plant", "cup"];

    public AnalysisHarness()
    {
        var policy = DetectionPolicy.Create(TargetClasses, 0.25).Value;
        var runner = new StageRunner(Time, Options, Metrics, NullLogger<StageRunner>.Instance);
        var pipeline = new ImageAnalysisPipeline(Reader, Verifier, Detector, Recognizer, policy, runner);
        Handler = new AnalyzeImageHandler(pipeline, policy, Options, Time);
    }

    public ManualTimeProvider Time { get; } = new();

    public VisionOptions Options { get; } = new() { StageTimeoutSeconds = 60, MaxRetries = 3 };

    public FakeFileReader Reader { get; } = new();

    public FakeDecodeVerifier Verifier { get; } = new();

    public FakeDetector Detector { get; } = new();

    public FakeRecognizer Recognizer { get; } = new();

    public RecordingMetrics Metrics { get; } = new();

    public AnalyzeImageHandler Handler { get; }

    public static AnalyzeImageCommand Command(int attempt = 0) =>
        new(Guid.CreateVersion7(), Guid.CreateVersion7(), "2026/01/photo.jpg", "correlation-1", attempt);
}
