using AgroLens.Vision.Domain.Analyses;
using AgroLens.Vision.Domain.Common;

namespace AgroLens.Vision.Application;

public sealed record VisionOptions
{
    public const string ConsumerName = "vision.image-uploaded.v1";

    public const string ProducerName = "vision";

    public int StageTimeoutSeconds { get; init; } = 60;

    public int MaxRetries { get; init; } = 3;

    public IReadOnlyList<string> Classes { get; init; } = ["potted plant", "cup", "vase"];

    public double MinConfidence { get; init; } = 0.25;

    public Result Validate()
    {
        if (StageTimeoutSeconds <= 0)
        {
            return Result.Failure(Error.Validation(nameof(StageTimeoutSeconds), "StageTimeoutSeconds must be greater than zero."));
        }

        if (MaxRetries < 0)
        {
            return Result.Failure(Error.Validation(nameof(MaxRetries), "MaxRetries cannot be negative."));
        }

        var policy = DetectionPolicy.Create(Classes, MinConfidence);
        return policy.IsSuccess ? Result.Success() : Result.Failure(policy.Error);
    }
}
