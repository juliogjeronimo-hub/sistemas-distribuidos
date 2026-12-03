namespace AgroLens.Monitoring.Domain.Timelines;

public sealed record ReadingMatch(TemperaturePoint Reading, int DeltaSeconds);
