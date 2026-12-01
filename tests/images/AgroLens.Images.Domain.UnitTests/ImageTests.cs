using AgroLens.Images.Domain.Common;
using AgroLens.Images.Domain.Images;
using Xunit;

namespace AgroLens.Images.Domain.UnitTests;

public sealed class ImageTests
{
    private const string ValidSha = "ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789";
    private static readonly DateTimeOffset Now = new(2025, 1, 10, 12, 0, 0, TimeSpan.Zero);

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private static Result<Image> Register(
        DateTimeOffset? capturedAt = null,
        Guid? id = null,
        string storageKey = "2025/01/key.jpg",
        string contentType = "image/jpeg",
        long sizeBytes = 1024,
        string sha256 = ValidSha,
        string uploadedBy = "bob") =>
        Image.Register(
            id ?? Guid.CreateVersion7(),
            storageKey,
            contentType,
            sizeBytes,
            sha256,
            capturedAt ?? Now.AddHours(-1),
            CapturedAtSource.Client,
            uploadedBy,
            new FixedTimeProvider(Now));

    private static Image NewImage()
    {
        var result = Register();
        Assert.True(result.IsSuccess);
        return result.Value;
    }

    [Fact]
    public void Register_WithValidData_CreatesPendingImage()
    {
        var result = Register();

        Assert.True(result.IsSuccess);
        Assert.Equal(ImageStatus.Pending, result.Value.Status);
        Assert.Equal(Now, result.Value.UploadedAt);
        Assert.Equal(ValidSha.ToLowerInvariant(), result.Value.Sha256);
    }

    [Fact]
    public void Register_CapturedAtWithinSkew_Succeeds()
    {
        Assert.True(Register(Now.AddMinutes(5)).IsSuccess);
    }

    [Fact]
    public void Register_CapturedAtBeyondSkew_IsRejected()
    {
        var result = Register(Now.AddMinutes(5).AddSeconds(1));

        Assert.True(result.IsFailure);
        Assert.Equal("Validation.CapturedAt", result.Error.Code);
    }

    [Fact]
    public void Register_FutureCapturedAtWithOffset_ComparesInUtc()
    {
        var capturedAt = new DateTimeOffset(Now.AddHours(1).DateTime, TimeSpan.FromHours(-3));

        Assert.True(Register(capturedAt).IsFailure);
    }

    [Fact]
    public void Register_EmptyId_IsRejected()
    {
        var result = Register(id: Guid.Empty);

        Assert.Equal("Validation.Id", result.Error.Code);
    }

    [Theory]
    [InlineData("", "Validation.StorageKey")]
    [InlineData(" ", "Validation.StorageKey")]
    public void Register_BlankStorageKey_IsRejected(string value, string code)
    {
        Assert.Equal(code, Register(storageKey: value).Error.Code);
    }

    [Fact]
    public void Register_BlankContentType_IsRejected()
    {
        Assert.Equal("Validation.ContentType", Register(contentType: " ").Error.Code);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Register_NonPositiveSize_IsRejected(long size)
    {
        Assert.Equal("Validation.SizeBytes", Register(sizeBytes: size).Error.Code);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    public void Register_InvalidSha256_IsRejected(string sha)
    {
        Assert.Equal("Validation.Sha256", Register(sha256: sha).Error.Code);
    }

    [Fact]
    public void Register_BlankUploadedBy_IsRejected()
    {
        Assert.Equal("Validation.UploadedBy", Register(uploadedBy: " ").Error.Code);
    }

    [Fact]
    public void MarkProcessing_FromPending_Succeeds()
    {
        var image = NewImage();

        Assert.True(image.MarkProcessing().IsSuccess);
        Assert.Equal(ImageStatus.Processing, image.Status);
    }

    [Fact]
    public void MarkProcessing_WhenAlreadyProcessing_Fails()
    {
        var image = NewImage();
        image.MarkProcessing();

        var result = image.MarkProcessing();

        Assert.Equal("Image.InvalidTransition", result.Error.Code);
        Assert.Equal(ImageStatus.Processing, image.Status);
    }

    [Fact]
    public void Complete_FromProcessing_Succeeds()
    {
        var image = NewImage();
        image.MarkProcessing();

        Assert.True(image.Complete().IsSuccess);
        Assert.Equal(ImageStatus.Completed, image.Status);
    }

    [Fact]
    public void Complete_FromPending_Fails()
    {
        var image = NewImage();

        Assert.Equal("Image.InvalidTransition", image.Complete().Error.Code);
        Assert.Equal(ImageStatus.Pending, image.Status);
    }

    [Fact]
    public void Fail_FromPendingOrProcessing_SetsError()
    {
        var pending = NewImage();
        var processing = NewImage();
        processing.MarkProcessing();

        Assert.True(pending.Fail("boom").IsSuccess);
        Assert.True(processing.Fail("boom").IsSuccess);
        Assert.Equal(ImageStatus.Failed, pending.Status);
        Assert.Equal("boom", processing.ProcessingError);
    }

    [Fact]
    public void Fail_WithBlankReason_IsRejected()
    {
        var image = NewImage();

        Assert.Equal("Validation.Reason", image.Fail(" ").Error.Code);
        Assert.Equal(ImageStatus.Pending, image.Status);
    }

    [Fact]
    public void TerminalStates_RejectFurtherTransitions()
    {
        var completed = NewImage();
        completed.MarkProcessing();
        completed.Complete();
        var failed = NewImage();
        failed.Fail("boom");

        Assert.True(completed.Fail("late").IsFailure);
        Assert.True(completed.MarkProcessing().IsFailure);
        Assert.True(failed.MarkProcessing().IsFailure);
        Assert.True(failed.Complete().IsFailure);
    }

    [Fact]
    public void MarkProcessingStarted_FromPending_Succeeds()
    {
        var image = NewImage();
        var startedAt = Now;

        var result = image.MarkProcessingStarted(startedAt);

        Assert.True(result.IsSuccess);
        Assert.Equal(ImageStatus.Processing, image.Status);
        Assert.Equal(startedAt, image.ProcessingStartedAt);
    }

    [Fact]
    public void MarkProcessingStarted_FromProcessing_Fails()
    {
        var image = NewImage();
        image.MarkProcessing();

        var result = image.MarkProcessingStarted(Now);

        Assert.True(result.IsFailure);
        Assert.Equal("Image.InvalidTransition", result.Error.Code);
        Assert.Null(image.ProcessingStartedAt);
    }

    [Fact]
    public void MarkProcessingStarted_WithDefaultTimestamp_Fails()
    {
        var image = NewImage();

        var result = image.MarkProcessingStarted(default);

        Assert.True(result.IsFailure);
        Assert.Equal("Validation.startedAt", result.Error.Code);
    }

    [Fact]
    public void CompleteAnalysis_FromPending_Succeeds()
    {
        var image = NewImage();
        var detections = new List<Detection>
        {
            new("cup", 0.95, 10, 20, 100, 150)
        };
        var ocr = new OcrResult("Hello", "eng", Now);

        var result = image.CompleteAnalysis(detections, ocr, Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(ImageStatus.Completed, image.Status);
        Assert.Single(image.Detections);
        Assert.Equal("cup", image.Detections[0].ClassName);
        Assert.Equal("Hello", image.Ocr?.Text);
        Assert.Equal(Now, image.ProcessedAt);
    }

    [Fact]
    public void CompleteAnalysis_FromProcessing_Succeeds()
    {
        var image = NewImage();
        image.MarkProcessing();
        var detections = new List<Detection>();
        var ocr = new OcrResult("", "eng", Now);

        var result = image.CompleteAnalysis(detections, ocr, Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(ImageStatus.Completed, image.Status);
    }

    [Fact]
    public void CompleteAnalysis_FromCompleted_Fails()
    {
        var image = NewImage();
        image.MarkProcessing();
        var detections = new List<Detection>();
        var ocr = new OcrResult("", "eng", Now);
        image.CompleteAnalysis(detections, ocr, Now);

        var result = image.CompleteAnalysis(detections, ocr, Now.AddSeconds(1));

        Assert.True(result.IsFailure);
        Assert.Equal("Image.InvalidTransition", result.Error.Code);
    }

    [Fact]
    public void CompleteAnalysis_WithNullDetections_Fails()
    {
        var image = NewImage();
        var ocr = new OcrResult("", "eng", Now);

        var result = image.CompleteAnalysis(null!, ocr, Now);

        Assert.True(result.IsFailure);
        Assert.Equal("Validation.detections", result.Error.Code);
    }

    [Fact]
    public void CompleteAnalysis_WithNullOcr_Fails()
    {
        var image = NewImage();
        var detections = new List<Detection>();

        var result = image.CompleteAnalysis(detections, null!, Now);

        Assert.True(result.IsFailure);
        Assert.Equal("Validation.ocr", result.Error.Code);
    }

    [Fact]
    public void CompleteAnalysis_WithDefaultTimestamp_Fails()
    {
        var image = NewImage();
        var detections = new List<Detection>();
        var ocr = new OcrResult("", "eng", Now);

        var result = image.CompleteAnalysis(detections, ocr, default);

        Assert.True(result.IsFailure);
        Assert.Equal("Validation.completedAt", result.Error.Code);
    }

    [Fact]
    public void FailAnalysis_FromPending_Succeeds()
    {
        var image = NewImage();

        var result = image.FailAnalysis("Decode: file not found", Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(ImageStatus.Failed, image.Status);
        Assert.Equal("Decode: file not found", image.ProcessingError);
        Assert.Equal(Now, image.ProcessedAt);
    }

    [Fact]
    public void FailAnalysis_FromProcessing_Succeeds()
    {
        var image = NewImage();
        image.MarkProcessing();

        var result = image.FailAnalysis("Detect: timeout", Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(ImageStatus.Failed, image.Status);
    }

    [Fact]
    public void FailAnalysis_FromCompleted_Fails()
    {
        var image = NewImage();
        image.MarkProcessing();
        image.Complete();

        var result = image.FailAnalysis("boom", Now);

        Assert.True(result.IsFailure);
        Assert.Equal("Image.InvalidTransition", result.Error.Code);
    }

    [Fact]
    public void FailAnalysis_WithBlankReason_Fails()
    {
        var image = NewImage();

        var result = image.FailAnalysis(" ", Now);

        Assert.True(result.IsFailure);
        Assert.Equal("Validation.reason", result.Error.Code);
    }

    [Fact]
    public void FailAnalysis_WithDefaultTimestamp_Fails()
    {
        var image = NewImage();

        var result = image.FailAnalysis("boom", default);

        Assert.True(result.IsFailure);
        Assert.Equal("Validation.failedAt", result.Error.Code);
    }

    [Fact]
    public void CompleteAnalysis_PreservesMultipleDetections()
    {
        var image = NewImage();
        var detections = new List<Detection>
        {
            new("cup", 0.95, 10, 20, 100, 150),
            new("potted plant", 0.87, 200, 100, 150, 300)
        };
        var ocr = new OcrResult("Label text", "eng", Now);

        image.CompleteAnalysis(detections, ocr, Now);

        Assert.Equal(2, image.Detections.Count);
        Assert.Equal("cup", image.Detections[0].ClassName);
        Assert.Equal("potted plant", image.Detections[1].ClassName);
        Assert.Equal(0.95, image.Detections[0].Confidence);
        Assert.Equal(0.87, image.Detections[1].Confidence);
    }

    [Fact]
    public void Completed_AndFailed_AreTerminalStates()
    {
        var completed = NewImage();
        completed.MarkProcessing();
        completed.Complete();

        Assert.True(completed.MarkProcessingStarted(Now).IsFailure);
        Assert.True(completed.FailAnalysis("late", Now).IsFailure);
        Assert.True(completed.CompleteAnalysis([], new OcrResult("", "eng", Now), Now).IsFailure);

        var failed = NewImage();
        failed.FailAnalysis("boom", Now);

        Assert.True(failed.MarkProcessingStarted(Now).IsFailure);
        Assert.True(failed.CompleteAnalysis([], new OcrResult("", "eng", Now), Now).IsFailure);
    }
}
