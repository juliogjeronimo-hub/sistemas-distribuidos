using AgroLens.Climate.Application.Abstractions;
using AgroLens.Climate.Application.Abstractions.Messaging;
using AgroLens.Climate.Domain.Common;
using AgroLens.Climate.Domain.Temperatures;

namespace AgroLens.Climate.Application.UseCases.Temperatures;

public sealed class GetTemperaturesHandler(ITemperatureReader reader, ClimateSettings settings)
    : IQueryHandler<GetTemperaturesQuery, TemperaturesResponse>
{
    private const string CelsiusUnit = "celsius";

    public async Task<Result<TemperaturesResponse>> HandleAsync(
        GetTemperaturesQuery query, CancellationToken ct = default)
    {
        var range = TimeRange.Create(query.From, query.To, settings.MaxRangeDays);
        if (range.IsFailure)
        {
            return range.Error;
        }

        var readings = await reader.ReadAsync(range.Value, ct);
        if (readings.IsFailure)
        {
            return readings.Error;
        }

        var ordered = readings.Value.OrderBy(r => r.Timestamp).ToList();
        return new TemperaturesResponse(range.Value.From, range.Value.To, CelsiusUnit, ordered);
    }
}
