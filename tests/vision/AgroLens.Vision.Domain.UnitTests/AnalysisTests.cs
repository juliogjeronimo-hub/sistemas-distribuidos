using AgroLens.Vision.Domain.Analyses;
using Xunit;

namespace AgroLens.Vision.Domain.UnitTests;

public sealed class AnalysisTests
{
    private static readonly DateTimeOffset CreatedAt = new(2026, 11, 10, 14, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Start_ValidIds_StartsInProcessing()
    {
        var result = Analysis.Start(Guid.NewGuid(), Guid.NewGuid(), CreatedAt);

        Assert.True(result.IsSuccess);
        Assert.Equal(AnalysisStatus.Processing, result.Value.Status);
        Assert.Empty(result.Value.Detections);
    }

    [Fact]
    public void Start_EmptyImageId_Fails()
    {
        var result = Analysis.Start(Guid.NewGuid(), Guid.Empty, CreatedAt);

        Assert.True(result.IsFailure);
    }

    [Fact]
    public void Complete_KeepsOnlyConfiguredClassesAboveThreshold()
    {
        var analysis = Analysis.Start(Guid.NewGuid(), Guid.NewGuid(), CreatedAt).Value;
        var policy = DetectionPolicy.Create(["potted plant", "cup"], 0.25).Value;
        var ocr = OcrResult.Create("", "por+eng", 120).Value;
        var detections = new[]
        {
            Detection.Create("cup", 0.9, 0, 0, 10, 10).Value,
            Detection.Create("cup", 0.1, 0, 0, 10, 10).Value,
            Detection.Create("dog", 0.95, 0, 0, 10, 10).Value,
            Detection.Create("potted plant", 0.25, 5, 5, 20, 30).Value,
        };

        var result = analysis.Complete(detections, policy, ocr, "yolov8n", "8.3.0", 340);

        Assert.True(result.IsSuccess);
        Assert.Equal(AnalysisStatus.Completed, analysis.Status);
        Assert.Equal(["cup", "potted plant"], analysis.Detections.Select(d => d.ClassName).Order());
        Assert.Equal(340, analysis.DetectDurationMs);
        Assert.Equal("yolov8n", analysis.ModelName);
        Assert.Same(ocr, analysis.Ocr);
    }

    [Fact]
    public void Complete_Twice_Fails()
    {
        var analysis = Analysis.Start(Guid.NewGuid(), Guid.NewGuid(), CreatedAt).Value;
        var policy = DetectionPolicy.Create(["cup"], 0.25).Value;
        var ocr = OcrResult.Create("", "por+eng", 0).Value;
        analysis.Complete([], policy, ocr, "yolov8n", "8.3.0", 10);

        var second = analysis.Complete([], policy, ocr, "yolov8n", "8.3.0", 10);

        Assert.True(second.IsFailure);
        Assert.Equal("Analysis.InvalidTransition", second.Error.Code);
    }

    [Fact]
    public void Fail_AfterCompletion_Fails()
    {
        var analysis = Analysis.Start(Guid.NewGuid(), Guid.NewGuid(), CreatedAt).Value;
        var policy = DetectionPolicy.Create(["cup"], 0.25).Value;
        var ocr = OcrResult.Create("", "por+eng", 0).Value;
        analysis.Complete([], policy, ocr, "yolov8n", "8.3.0", 10);

        var result = analysis.Fail(AnalysisFailureStage.Decode, "corrupted file");

        Assert.True(result.IsFailure);
        Assert.Equal(AnalysisStatus.Completed, analysis.Status);
    }

    [Fact]
    public void Fail_SetsStageAndReason()
    {
        var analysis = Analysis.Start(Guid.NewGuid(), Guid.NewGuid(), CreatedAt).Value;

        var result = analysis.Fail(AnalysisFailureStage.Decode, "corrupted file");

        Assert.True(result.IsSuccess);
        Assert.Equal(AnalysisStatus.Failed, analysis.Status);
        Assert.Equal(AnalysisFailureStage.Decode, analysis.FailureStage);
        Assert.Equal("corrupted file", analysis.FailureReason);
    }
}
