using System.Text.RegularExpressions;
using AgroLens.Images.Domain.Common;

namespace AgroLens.Images.Domain.Images;

public sealed partial class Image
{
    public static readonly TimeSpan MaxFutureSkew = TimeSpan.FromMinutes(5);

    private Image(
        Guid id,
        string storageKey,
        string contentType,
        long sizeBytes,
        string sha256,
        DateTimeOffset capturedAt,
        CapturedAtSource capturedAtSource,
        DateTimeOffset uploadedAt,
        string uploadedBy)
    {
        Id = id;
        StorageKey = storageKey;
        ContentType = contentType;
        SizeBytes = sizeBytes;
        Sha256 = sha256;
        CapturedAt = capturedAt;
        CapturedAtSource = capturedAtSource;
        UploadedAt = uploadedAt;
        UploadedBy = uploadedBy;
        Status = ImageStatus.Pending;
    }

    public Guid Id { get; }
    public string StorageKey { get; }
    public string ContentType { get; }
    public long SizeBytes { get; }
    public string Sha256 { get; }
    public DateTimeOffset CapturedAt { get; }
    public CapturedAtSource CapturedAtSource { get; }
    public DateTimeOffset UploadedAt { get; }
    public string UploadedBy { get; }
    public ImageStatus Status { get; private set; }
    public string? ProcessingError { get; private set; }
    public DateTimeOffset? ProcessingStartedAt { get; private set; }
    public DateTimeOffset? ProcessedAt { get; private set; }
    public IReadOnlyList<Detection> Detections { get; private set; } = [];
    public OcrResult? Ocr { get; private set; }

    public static Result<Image> Register(
        Guid id,
        string storageKey,
        string contentType,
        long sizeBytes,
        string sha256,
        DateTimeOffset capturedAt,
        CapturedAtSource capturedAtSource,
        string uploadedBy,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);

        if (id == Guid.Empty)
        {
            return Error.Validation(nameof(Id), "Id is required.");
        }

        if (string.IsNullOrWhiteSpace(storageKey))
        {
            return Error.Validation(nameof(StorageKey), "StorageKey is required.");
        }

        if (string.IsNullOrWhiteSpace(contentType))
        {
            return Error.Validation(nameof(ContentType), "ContentType is required.");
        }

        if (sizeBytes <= 0)
        {
            return Error.Validation(nameof(SizeBytes), "SizeBytes must be greater than zero.");
        }

        if (string.IsNullOrWhiteSpace(sha256) || !Sha256Pattern().IsMatch(sha256))
        {
            return Error.Validation(nameof(Sha256), "Sha256 must be 64 hexadecimal characters.");
        }

        if (string.IsNullOrWhiteSpace(uploadedBy))
        {
            return Error.Validation(nameof(UploadedBy), "UploadedBy is required.");
        }

        if (!Enum.IsDefined(capturedAtSource))
        {
            return Error.Validation(nameof(CapturedAtSource), "CapturedAtSource is invalid.");
        }

        var now = timeProvider.GetUtcNow();
        if (capturedAt.ToUniversalTime() > now + MaxFutureSkew)
        {
            return Error.Validation(nameof(CapturedAt), "CapturedAt cannot be more than 5 minutes in the future.");
        }

        return new Image(
            id,
            storageKey,
            contentType,
            sizeBytes,
            sha256.ToLowerInvariant(),
            capturedAt.ToUniversalTime(),
            capturedAtSource,
            now,
            uploadedBy);
    }

    public Result MarkProcessing() =>
        Transition(ImageStatus.Processing, [ImageStatus.Pending]);

    public Result MarkProcessingStarted(DateTimeOffset startedAt)
    {
        if (startedAt == default)
        {
            return Error.Validation(nameof(startedAt), "ProcessingStartedAt is required.");
        }

        if (Status != ImageStatus.Pending)
        {
            return new Error(
                "Image.InvalidTransition",
                $"Cannot mark processing started from {Status}.");
        }

        ProcessingStartedAt = startedAt;
        Status = ImageStatus.Processing;
        return Result.Success();
    }

    public Result CompleteAnalysis(IReadOnlyList<Detection> detections, OcrResult ocr, DateTimeOffset completedAt)
    {
        if (detections == null)
        {
            return Error.Validation(nameof(detections), "Detections are required.");
        }

        if (ocr == null)
        {
            return Error.Validation(nameof(ocr), "OCR result is required.");
        }

        if (completedAt == default)
        {
            return Error.Validation(nameof(completedAt), "CompletedAt is required.");
        }

        if (Status is not (ImageStatus.Pending or ImageStatus.Processing))
        {
            return new Error(
                "Image.InvalidTransition",
                $"Cannot complete analysis from {Status}.");
        }

        Detections = detections;
        Ocr = ocr;
        ProcessedAt = completedAt;
        Status = ImageStatus.Completed;
        return Result.Success();
    }

    // Rehydrates persisted results on the read path. Status is not changed; writes must go through CompleteAnalysis.
    public void RestoreAnalysisResults(IReadOnlyList<Detection> detections, OcrResult? ocr)
    {
        Detections = detections;
        Ocr = ocr;
    }

    public Result FailAnalysis(string reason, DateTimeOffset failedAt)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            return Error.Validation(nameof(reason), "Failure reason is required.");
        }

        if (failedAt == default)
        {
            return Error.Validation(nameof(failedAt), "FailedAt is required.");
        }

        if (Status is not (ImageStatus.Pending or ImageStatus.Processing))
        {
            return new Error(
                "Image.InvalidTransition",
                $"Cannot fail analysis from {Status}.");
        }

        ProcessingError = reason;
        ProcessedAt = failedAt;
        Status = ImageStatus.Failed;
        return Result.Success();
    }

    public Result Complete() =>
        Transition(ImageStatus.Completed, [ImageStatus.Processing]);

    public Result Fail(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            return Error.Validation("Reason", "Failure reason is required.");
        }

        var result = Transition(ImageStatus.Failed, [ImageStatus.Pending, ImageStatus.Processing]);
        if (result.IsSuccess)
        {
            ProcessingError = reason;
        }

        return result;
    }

    private Result Transition(ImageStatus target, ImageStatus[] allowedFrom)
    {
        if (!allowedFrom.Contains(Status))
        {
            return new Error(
                "Image.InvalidTransition",
                $"Cannot move image from {Status} to {target}.");
        }

        Status = target;
        return Result.Success();
    }

    [GeneratedRegex("^[0-9a-fA-F]{64}$")]
    private static partial Regex Sha256Pattern();
}
