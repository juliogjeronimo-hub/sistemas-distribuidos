using AgroLens.Vision.Domain.Common;

namespace AgroLens.Vision.Domain.Analyses;

public sealed class Analysis
{
    private readonly List<Detection> _detections = [];

    private Analysis(Guid id, Guid imageId, DateTimeOffset createdAt)
    {
        Id = id;
        ImageId = imageId;
        CreatedAt = createdAt;
        Status = AnalysisStatus.Processing;
    }

    public Guid Id { get; }

    public Guid ImageId { get; }

    public DateTimeOffset CreatedAt { get; }

    public AnalysisStatus Status { get; private set; }

    public IReadOnlyList<Detection> Detections => _detections;

    public OcrResult? Ocr { get; private set; }

    public string? ModelName { get; private set; }

    public string? ModelVersion { get; private set; }

    public long DetectDurationMs { get; private set; }

    public AnalysisFailureStage? FailureStage { get; private set; }

    public string? FailureReason { get; private set; }

    public static Result<Analysis> Start(Guid id, Guid imageId, DateTimeOffset createdAt)
    {
        if (id == Guid.Empty)
        {
            return Error.Validation(nameof(Id), "Id is required.");
        }

        if (imageId == Guid.Empty)
        {
            return Error.Validation(nameof(ImageId), "ImageId is required.");
        }

        return new Analysis(id, imageId, createdAt);
    }

    public Result<Analysis> Complete(
        IEnumerable<Detection> detections,
        DetectionPolicy policy,
        OcrResult ocr,
        string modelName,
        string modelVersion,
        long detectDurationMs)
    {
        ArgumentNullException.ThrowIfNull(detections);
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(ocr);

        if (Status != AnalysisStatus.Processing)
        {
            return Error.InvalidTransition($"Cannot complete an analysis in status {Status}.");
        }

        if (string.IsNullOrWhiteSpace(modelName))
        {
            return Error.Validation(nameof(ModelName), "ModelName is required.");
        }

        if (string.IsNullOrWhiteSpace(modelVersion))
        {
            return Error.Validation(nameof(ModelVersion), "ModelVersion is required.");
        }

        if (detectDurationMs < 0)
        {
            return Error.Validation(nameof(DetectDurationMs), "DetectDurationMs must not be negative.");
        }

        _detections.AddRange(detections.Where(policy.Accepts));
        Ocr = ocr;
        ModelName = modelName;
        ModelVersion = modelVersion;
        DetectDurationMs = detectDurationMs;
        Status = AnalysisStatus.Completed;
        return this;
    }

    public Result<Analysis> Fail(AnalysisFailureStage stage, string reason)
    {
        if (Status != AnalysisStatus.Processing)
        {
            return Error.InvalidTransition($"Cannot fail an analysis in status {Status}.");
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            return Error.Validation(nameof(FailureReason), "FailureReason is required.");
        }

        FailureStage = stage;
        FailureReason = reason;
        Status = AnalysisStatus.Failed;
        return this;
    }
}
