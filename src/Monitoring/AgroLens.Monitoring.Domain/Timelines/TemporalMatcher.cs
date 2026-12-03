namespace AgroLens.Monitoring.Domain.Timelines;

public static class TemporalMatcher
{
    public static Timeline Build(
        IEnumerable<TemperaturePoint> readings,
        IEnumerable<TimelineImage> images,
        TimeSpan tolerance)
    {
        if (tolerance < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(tolerance), "The tolerance must not be negative.");
        }

        var orderedReadings = readings.OrderBy(reading => reading.Timestamp).ToList();

        var matchedImages = images
            .OrderBy(image => image.CapturedAt)
            .Select(image => image with
            {
                NearestReading = FindNearest(orderedReadings, image.CapturedAt, tolerance),
            })
            .ToList();

        return new Timeline(orderedReadings, matchedImages);
    }

    private static ReadingMatch? FindNearest(
        List<TemperaturePoint> orderedReadings,
        DateTimeOffset capturedAt,
        TimeSpan tolerance)
    {
        var next = FirstAtOrAfter(orderedReadings, capturedAt);

        TemperaturePoint? nearest = null;
        var nearestDistance = TimeSpan.MaxValue;

        // The earlier candidate is checked first, so a tie keeps the earlier reading.
        foreach (var index in new[] { next - 1, next })
        {
            if (index < 0 || index >= orderedReadings.Count)
            {
                continue;
            }

            var distance = (capturedAt - orderedReadings[index].Timestamp).Duration();
            if (distance < nearestDistance)
            {
                nearest = orderedReadings[index];
                nearestDistance = distance;
            }
        }

        if (nearest is null || nearestDistance > tolerance)
        {
            return null;
        }

        return new ReadingMatch(nearest, (int)Math.Round(nearestDistance.TotalSeconds));
    }

    private static int FirstAtOrAfter(List<TemperaturePoint> orderedReadings, DateTimeOffset instant)
    {
        var low = 0;
        var high = orderedReadings.Count;

        while (low < high)
        {
            var middle = low + ((high - low) / 2);
            if (orderedReadings[middle].Timestamp < instant)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low;
    }
}
