namespace AgroLens.Climate.Infrastructure.Influx;

public sealed class InfluxOptions
{
    public const string SectionName = "Influx";

    public string Url { get; set; } = string.Empty;
    public int ApiVersion { get; set; } = 2;
    public string Org { get; set; } = string.Empty;
    public string Bucket { get; set; } = string.Empty;
    public string Measurement { get; set; } = string.Empty;
    public string Field { get; set; } = "value";
    public string SensorTag { get; set; } = "sensor";
    public int TimeoutSeconds { get; set; } = 5;
    public bool ResilienceEnabled { get; set; } = true;
    public string Token { get; set; } = string.Empty;
}
