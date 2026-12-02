using AgroLens.Vision.Application.Pipeline;
using AgroLens.Vision.Application.Ports;
using AgroLens.Vision.Domain.Analyses;
using AgroLens.Vision.Domain.Common;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AgroLens.Vision.Application.UnitTests;

public class ImageAnalysisPipelineTests
{
    private static readonly string[] TargetClasses = ["potted plant", "cup"];

    private readonly FakeFileReader _reader = new();
    private readonly FakeDecodeVerifier _verifier = new();
    private readonly FakeDetector _detector = new();
    private readonly FakeRecognizer _recognizer = new();
    private readonly ManualTimeProvider _time = new();
    private readonly RecordingMetrics _metrics = new();

    private ImageAnalysisPipeline CreatePipeline()
    {
        var runner = new StageRunner(
            _time,
            new VisionOptions { StageTimeoutSeconds = 60 },
            _metrics,
            NullLogger<StageRunner>.Instance);
        var policy = DetectionPolicy.Create(TargetClasses, 0.25).Value;
        return new ImageAnalysisPipeline(_reader, _verifier, _detector, _recognizer, policy, runner);
    }

    [Fact]
    public async Task RunAsync_FileMissing_ReturnsPermanentLoadFailureWithoutDecodeDetectOrOcr()
    {
        _reader.Behavior = () => Result.Failure<Stream>(AnalysisErrors.ImageNotFound("2026/missing.jpg"));

        var result = await CreatePipeline().RunAsync("2026/missing.jpg", CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(AnalysisFailureStage.Load, result.Failure!.Stage);
        Assert.True(result.Failure.IsPermanent);
        Assert.Equal(0, _verifier.Calls);
        Assert.Equal(0, _detector.Calls);
        Assert.Equal(0, _recognizer.Calls);
    }

    [Fact]
    public async Task RunAsync_FileEmpty_ReturnsPermanentLoadFailureWithoutDecodeDetectOrOcr()
    {
        _reader.Behavior = () => Result.Failure<Stream>(AnalysisErrors.ImageUnreadable("empty.jpg", "file is empty"));

        var result = await CreatePipeline().RunAsync("empty.jpg", CancellationToken.None);

        Assert.Equal(AnalysisFailureStage.Load, result.Failure!.Stage);
        Assert.True(result.Failure.IsPermanent);
        Assert.Equal(0, _verifier.Calls);
        Assert.Equal(0, _detector.Calls);
        Assert.Equal(0, _recognizer.Calls);
    }

    [Fact]
    public async Task RunAsync_ImageUndecodable_ReturnsPermanentDecodeFailureWithoutDetectOrOcr()
    {
        _reader.Behavior = () => Result.Success<Stream>(new MemoryStream([1, 2, 3]));
        _verifier.Behavior = () => Result.Failure(AnalysisErrors.ImageUndecodable("unknown format"));

        var result = await CreatePipeline().RunAsync("corrupt.jpg", CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(AnalysisFailureStage.Decode, result.Failure!.Stage);
        Assert.True(result.Failure.IsPermanent);
        Assert.Equal(1, _verifier.Calls);
        Assert.Equal(0, _detector.Calls);
        Assert.Equal(0, _recognizer.Calls);
    }

    [Fact]
    public async Task RunAsync_DetectionWithTarget_RunsOcrAfterDetect()
    {
        _detector.Behavior = _ => Task.FromResult(Result.Success<IReadOnlyList<RawDetection>>(
            [new RawDetection("cup", 0.91, 10, 20, 30, 40)]));
        _recognizer.Behavior = () => Result.Success(new TextRecognition("LOTE 42", "por+eng", 35));

        var result = await CreatePipeline().RunAsync("photo.jpg", CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, _detector.Calls);
        Assert.Equal(1, _recognizer.Calls);
        Assert.Single(result.Output!.Detections);
        Assert.Equal("LOTE 42", result.Output.Ocr!.Text);
    }

    [Fact]
    public async Task RunAsync_DetectionsOutsideFilter_SkipsOcr()
    {
        _detector.Behavior = _ => Task.FromResult(Result.Success<IReadOnlyList<RawDetection>>(
        [
            new RawDetection("person", 0.99, 0, 0, 200, 300),
            new RawDetection("cup", 0.10, 5, 5, 8, 8),
        ]));

        var result = await CreatePipeline().RunAsync("photo.jpg", CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, _detector.Calls);
        Assert.Equal(0, _recognizer.Calls);
        Assert.Null(result.Output!.Ocr);
    }

    [Fact]
    public async Task RunAsync_OcrFails_ReturnsFailureAtOcrStage()
    {
        _detector.Behavior = _ => Task.FromResult(Result.Success<IReadOnlyList<RawDetection>>(
            [new RawDetection("cup", 0.91, 10, 20, 30, 40)]));
        _recognizer.Behavior = () => Result.Failure<TextRecognition>(AnalysisErrors.OcrFailed(1, "unreadable input"));

        var result = await CreatePipeline().RunAsync("photo.jpg", CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(AnalysisFailureStage.Ocr, result.Failure!.Stage);
        Assert.Equal(1, _recognizer.Calls);
    }

    [Fact]
    public async Task RunAsync_DetectFails_SkipsOcr()
    {
        _detector.Behavior = _ => Task.FromResult(Result.Failure<IReadOnlyList<RawDetection>>(
            AnalysisErrors.DetectionFailed("session crashed")));

        var result = await CreatePipeline().RunAsync("photo.jpg", CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(AnalysisFailureStage.Detect, result.Failure!.Stage);
        Assert.Equal(0, _recognizer.Calls);
    }
}
