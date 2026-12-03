using AgroLens.Monitoring.Application.Abstractions;
using AgroLens.Monitoring.Domain.Common;
using AgroLens.Monitoring.Domain.Timelines;

namespace AgroLens.Monitoring.Infrastructure.Http;

public sealed class ClimateClient(HttpClient http) : IClimateClient
{
    public async Task<Result<IReadOnlyList<TemperaturePoint>>> ReadAsync(TimeRange range, CancellationToken ct = default)
    {
        var url = $"v1/temperatures?{UpstreamHttp.Query(range.From, range.To)}";
        var response = await UpstreamHttp.GetJsonAsync<TemperaturesPayload>(http, url, ct);
        if (response.IsFailure)
        {
            return response.Error;
        }

        IReadOnlyList<TemperaturePoint> points = response.Value.Readings
            .Select(reading => new TemperaturePoint(reading.Timestamp, reading.Value, reading.Sensor))
            .ToList();
        return Result.Ok(points);
    }
}

public sealed record TemperaturesPayload(IReadOnlyList<TemperatureReadingPayload> Readings);

public sealed record TemperatureReadingPayload(DateTimeOffset Timestamp, decimal Value, string? Sensor);
