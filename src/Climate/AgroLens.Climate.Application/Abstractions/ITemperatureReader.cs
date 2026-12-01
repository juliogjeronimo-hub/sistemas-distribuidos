using AgroLens.Climate.Domain.Common;
using AgroLens.Climate.Domain.Temperatures;

namespace AgroLens.Climate.Application.Abstractions;

public interface ITemperatureReader
{
    Task<Result<IReadOnlyList<TemperatureReading>>> ReadAsync(TimeRange range, CancellationToken ct = default);
}
