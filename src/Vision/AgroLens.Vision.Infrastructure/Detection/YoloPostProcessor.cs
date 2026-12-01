using AgroLens.Vision.Application.Ports;

namespace AgroLens.Vision.Infrastructure.Detection;

// Output layout is [4 + classCount, anchorCount] row-major: rows 0..3 hold cx, cy, w, h in
// letterboxed input pixels, and rows 4.. hold one score per class (YOLOv8 has no objectness).
public static class YoloPostProcessor
{
    private const int BoxRowCount = 4;

    public static IReadOnlyList<RawDetection> Decode(
        ReadOnlySpan<float> output,
        int classCount,
        int anchorCount,
        Letterbox letterbox,
        double minConfidence,
        double iouThreshold)
    {
        if (classCount > CocoClassNames.Names.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(classCount), "Model has more classes than the COCO name table.");
        }

        var candidates = new List<RawDetection>();
        for (var anchor = 0; anchor < anchorCount; anchor++)
        {
            var bestClass = 0;
            var bestScore = double.NegativeInfinity;
            for (var classIndex = 0; classIndex < classCount; classIndex++)
            {
                var score = output[(BoxRowCount + classIndex) * anchorCount + anchor];
                if (score > bestScore)
                {
                    bestScore = score;
                    bestClass = classIndex;
                }
            }

            if (bestScore < minConfidence)
            {
                continue;
            }

            var cx = output[anchor];
            var cy = output[anchorCount + anchor];
            var width = output[2 * anchorCount + anchor];
            var height = output[3 * anchorCount + anchor];
            var box = ToOriginalBox(cx, cy, width, height, letterbox);
            if (box is null)
            {
                continue;
            }

            candidates.Add(new RawDetection(
                CocoClassNames.Names[bestClass],
                bestScore,
                box.Value.X,
                box.Value.Y,
                box.Value.Width,
                box.Value.Height));
        }

        return SuppressOverlaps(candidates, iouThreshold);
    }

    public static double IntersectionOverUnion(RawDetection a, RawDetection b)
    {
        var left = Math.Max(a.X, b.X);
        var top = Math.Max(a.Y, b.Y);
        var right = Math.Min(a.X + a.Width, b.X + b.Width);
        var bottom = Math.Min(a.Y + a.Height, b.Y + b.Height);
        var intersection = Math.Max(0, right - left) * Math.Max(0, bottom - top);
        var union = a.Width * a.Height + b.Width * b.Height - intersection;
        return union <= 0 ? 0 : intersection / union;
    }

    private static (double X, double Y, double Width, double Height)? ToOriginalBox(
        float cx,
        float cy,
        float width,
        float height,
        Letterbox letterbox)
    {
        var left = Clamp((cx - width / 2.0 - letterbox.PadX) / letterbox.Scale, 0, letterbox.OriginalWidth);
        var top = Clamp((cy - height / 2.0 - letterbox.PadY) / letterbox.Scale, 0, letterbox.OriginalHeight);
        var right = Clamp((cx + width / 2.0 - letterbox.PadX) / letterbox.Scale, 0, letterbox.OriginalWidth);
        var bottom = Clamp((cy + height / 2.0 - letterbox.PadY) / letterbox.Scale, 0, letterbox.OriginalHeight);

        var boxWidth = right - left;
        var boxHeight = bottom - top;
        if (boxWidth <= 0 || boxHeight <= 0)
        {
            return null;
        }

        return (left, top, boxWidth, boxHeight);
    }

    private static List<RawDetection> SuppressOverlaps(List<RawDetection> candidates, double iouThreshold)
    {
        var kept = new List<RawDetection>();
        foreach (var candidate in candidates.OrderByDescending(detection => detection.Confidence))
        {
            var suppressed = kept.Any(existing =>
                existing.ClassName == candidate.ClassName
                && IntersectionOverUnion(existing, candidate) > iouThreshold);
            if (!suppressed)
            {
                kept.Add(candidate);
            }
        }

        return kept;
    }

    private static double Clamp(double value, double min, double max) =>
        Math.Min(Math.Max(value, min), max);
}
