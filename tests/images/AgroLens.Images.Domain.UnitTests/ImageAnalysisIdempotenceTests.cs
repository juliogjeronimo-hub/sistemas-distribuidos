using AgroLens.Images.Domain.Common;
using AgroLens.Images.Domain.Images;
using Xunit;

namespace AgroLens.Images.Domain.UnitTests;

public sealed class ImageAnalysisIdempotenceTests
{
    private const string ValidSha = "ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789";
    private static readonly DateTimeOffset Now = new(2025, 1, 10, 12, 0, 0, TimeSpan.Zero);

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private static Image CreateImage()
    {
        var result = Image.Register(
            Guid.CreateVersion7(),
            "test.jpg",
            "image/jpeg",
            1024,
            ValidSha,
            Now.AddHours(-1),
            CapturedAtSource.Client,
            "bob",
            new FixedTimeProvider(Now));

        Assert.True(result.IsSuccess);
        return result.Value;
    }

    [Fact]
    public void CompleteAnalysis_ThenAgain_SecondFails()
    {
        var image = CreateImage();
        image.MarkProcessing();

        var detections = new List<Detection> { new("cup", 0.95, 10, 20, 100, 150) };
        var ocr = new OcrResult("Label", "eng", Now);

        var first = image.CompleteAnalysis(detections, ocr, Now);
        Assert.True(first.IsSuccess);
        Assert.Equal(ImageStatus.Completed, image.Status);

        var second = image.CompleteAnalysis(detections, ocr, Now.AddSeconds(1));
        Assert.True(second.IsFailure);
        Assert.Equal("Image.InvalidTransition", second.Error.Code);
        Assert.Equal(ImageStatus.Completed, image.Status);
    }

    [Fact]
    public void FailAnalysis_ThenAgain_SecondFails()
    {
        var image = CreateImage();
        image.MarkProcessing();

        var first = image.FailAnalysis("Detect: timeout", Now);
        Assert.True(first.IsSuccess);
        Assert.Equal(ImageStatus.Failed, image.Status);

        var second = image.FailAnalysis("Ocr: timeout", Now.AddSeconds(1));
        Assert.True(second.IsFailure);
        Assert.Equal("Image.InvalidTransition", second.Error.Code);
        Assert.Equal(ImageStatus.Failed, image.Status);
        Assert.Equal("Detect: timeout", image.ProcessingError);
    }

    [Fact]
    public void MarkProcessingStarted_FromPending_ThenCompleteAnalysis_ValidSequence()
    {
        var image = CreateImage();

        var startResult = image.MarkProcessingStarted(Now);
        Assert.True(startResult.IsSuccess);
        Assert.Equal(ImageStatus.Processing, image.Status);
        Assert.Equal(Now, image.ProcessingStartedAt);

        var detections = new List<Detection> { new("potted plant", 0.87, 100, 50, 200, 250) };
        var ocr = new OcrResult("", "por", Now.AddSeconds(1));

        var completeResult = image.CompleteAnalysis(detections, ocr, Now.AddSeconds(1));
        Assert.True(completeResult.IsSuccess);
        Assert.Equal(ImageStatus.Completed, image.Status);
        Assert.Single(image.Detections);
        Assert.Equal("potted plant", image.Detections[0].ClassName);
        Assert.NotNull(image.ProcessedAt);
    }

    [Fact]
    public void OutOfOrderEvents_CompletedThenStarted_StartedIgnored()
    {
        var image = CreateImage();
        image.MarkProcessing();

        var detections = new List<Detection>();
        var ocr = new OcrResult("", "eng", Now);
        image.CompleteAnalysis(detections, ocr, Now);

        var result = image.MarkProcessingStarted(Now.AddSeconds(1));
        Assert.True(result.IsFailure);
        Assert.Equal("Image.InvalidTransition", result.Error.Code);
        Assert.Equal(ImageStatus.Completed, image.Status);
    }

    [Fact]
    public void OutOfOrderEvents_FailedThenAnalyzed_AnalyzedIgnored()
    {
        var image = CreateImage();
        image.MarkProcessing();
        image.FailAnalysis("Decode: corrupt file", Now);

        var detections = new List<Detection>();
        var ocr = new OcrResult("", "eng", Now.AddSeconds(1));
        var result = image.CompleteAnalysis(detections, ocr, Now.AddSeconds(1));

        Assert.True(result.IsFailure);
        Assert.Equal("Image.InvalidTransition", result.Error.Code);
        Assert.Equal(ImageStatus.Failed, image.Status);
        Assert.Equal("Decode: corrupt file", image.ProcessingError);
    }

    [Fact]
    public void MultipleDetections_PreservedInOrder()
    {
        var image = CreateImage();
        image.MarkProcessing();

        var detections = new List<Detection>
        {
            new("cup", 0.98, 50, 100, 150, 200),
            new("potted plant", 0.92, 300, 50, 200, 250),
            new("cup", 0.75, 10, 300, 100, 120)
        };
        var ocr = new OcrResult("Product Label", "eng+por", Now);

        var result = image.CompleteAnalysis(detections, ocr, Now);
        Assert.True(result.IsSuccess);
        Assert.Equal(3, image.Detections.Count);
        Assert.Equal("cup", image.Detections[0].ClassName);
        Assert.Equal(0.98, image.Detections[0].Confidence);
        Assert.Equal("potted plant", image.Detections[1].ClassName);
        Assert.Equal("cup", image.Detections[2].ClassName);
        Assert.Equal(0.75, image.Detections[2].Confidence);
        Assert.Equal("Product Label", image.Ocr!.Text);
        Assert.Equal("eng+por", image.Ocr.Languages);
    }
}
