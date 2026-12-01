using AgroLens.Vision.Domain.Common;

namespace AgroLens.Vision.Domain.Analyses;

public sealed class DetectionPolicy
{
    private readonly IReadOnlySet<string> _allowedClasses;

    private DetectionPolicy(IReadOnlySet<string> allowedClasses, double minConfidence)
    {
        _allowedClasses = allowedClasses;
        MinConfidence = minConfidence;
    }

    public double MinConfidence { get; }

    public static Result<DetectionPolicy> Create(IEnumerable<string> classNames, double minConfidence)
    {
        ArgumentNullException.ThrowIfNull(classNames);

        var classes = classNames.ToHashSet(StringComparer.Ordinal);
        if (classes.Count == 0 || classes.Any(string.IsNullOrWhiteSpace))
        {
            return Error.Validation("Classes", "At least one non-blank class name is required.");
        }

        if (!double.IsFinite(minConfidence) || minConfidence < 0 || minConfidence > 1)
        {
            return Error.Validation(nameof(MinConfidence), "MinConfidence must be between 0 and 1.");
        }

        return new DetectionPolicy(classes, minConfidence);
    }

    public bool Accepts(Detection detection)
    {
        ArgumentNullException.ThrowIfNull(detection);

        return detection.Confidence >= MinConfidence && _allowedClasses.Contains(detection.ClassName);
    }
}
