namespace AgroLens.Climate.Api.Telemetry;

/// <summary>
/// OpenTelemetry resource attributes bound from the <c>Telemetry</c> section.
/// </summary>
public sealed class TelemetryOptions
{
    public const string SectionName = "Telemetry";

    public string ServiceName { get; init; } = "agrolens-climate";

    public string ServiceVersion { get; init; } = "1.0.0";
}
