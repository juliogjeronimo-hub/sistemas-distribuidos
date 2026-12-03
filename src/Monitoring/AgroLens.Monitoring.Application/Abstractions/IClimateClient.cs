using AgroLens.Monitoring.Domain.Common;
using AgroLens.Monitoring.Domain.Timelines;

namespace AgroLens.Monitoring.Application.Abstractions;

public interface IClimateClient
{
    Task<Result<IReadOnlyList<TemperaturePoint>>> ReadAsync(TimeRange range, CancellationToken ct = default);
}
