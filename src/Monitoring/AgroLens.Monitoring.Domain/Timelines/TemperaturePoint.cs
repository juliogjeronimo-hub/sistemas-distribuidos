namespace AgroLens.Monitoring.Domain.Timelines;

public sealed record TemperaturePoint(DateTimeOffset Timestamp, decimal Value, string? Sensor);
