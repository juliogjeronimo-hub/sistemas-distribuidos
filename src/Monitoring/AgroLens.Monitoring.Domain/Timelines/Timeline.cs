namespace AgroLens.Monitoring.Domain.Timelines;

public sealed record Timeline(
    IReadOnlyList<TemperaturePoint> Temperatures,
    IReadOnlyList<TimelineImage> Images);
