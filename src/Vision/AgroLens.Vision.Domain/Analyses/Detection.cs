using AgroLens.Vision.Domain.Common;

namespace AgroLens.Vision.Domain.Analyses;

public sealed class Detection
{
    private Detection(string className, double confidence, double x, double y, double width, double height)
    {
        Id = Guid.CreateVersion7();
        ClassName = className;
        Confidence = confidence;
        X = x;
        Y = y;
        Width = width;
        Height = height;
    }

    public Guid Id { get; }

    public string ClassName { get; }

    public double Confidence { get; }

    public double X { get; }

    public double Y { get; }

    public double Width { get; }

    public double Height { get; }

    public static Result<Detection> Create(
        string className,
        double confidence,
        double x,
        double y,
        double width,
        double height)
    {
        if (string.IsNullOrWhiteSpace(className))
        {
            return Error.Validation(nameof(ClassName), "ClassName is required.");
        }

        if (!double.IsFinite(confidence) || confidence < 0 || confidence > 1)
        {
            return Error.Validation(nameof(Confidence), "Confidence must be between 0 and 1.");
        }

        if (!double.IsFinite(x) || !double.IsFinite(y) || x < 0 || y < 0)
        {
            return Error.Validation("BoundingBox", "Bounding box origin must be finite and non-negative.");
        }

        if (!double.IsFinite(width) || !double.IsFinite(height) || width <= 0 || height <= 0)
        {
            return Error.Validation("BoundingBox", "Bounding box size must be finite and greater than zero.");
        }

        return new Detection(className, confidence, x, y, width, height);
    }
}
