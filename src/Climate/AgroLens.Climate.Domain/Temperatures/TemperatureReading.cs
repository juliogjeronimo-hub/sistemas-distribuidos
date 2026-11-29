namespace AgroLens.Climate.Domain.Temperatures;

public sealed record TemperatureReading(DateTimeOffset Timestamp, decimal Value, string? Sensor);
