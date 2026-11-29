using AgroLens.Climate.Application.Abstractions.Messaging;
using AgroLens.Climate.Domain.Temperatures;

namespace AgroLens.Climate.Application.UseCases.Temperatures;

public sealed record GetTemperaturesQuery(DateTimeOffset? From, DateTimeOffset? To)
    : IQuery<TemperaturesResponse>;

public sealed record TemperaturesResponse(
    DateTimeOffset From,
    DateTimeOffset To,
    string Unit,
    IReadOnlyList<TemperatureReading> Readings);

public sealed record ClimateSettings(int MaxRangeDays = 31);
