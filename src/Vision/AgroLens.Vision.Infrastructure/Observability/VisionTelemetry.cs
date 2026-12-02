using System.Reflection;

namespace AgroLens.Vision.Infrastructure.Observability;

public static class VisionTelemetry
{
    public const string MeterName = "AgroLens.Vision";

    public const string ServiceName = "agrolens-vision";

    public static string ServiceVersion { get; } =
        Assembly.GetEntryAssembly()?.GetName().Version?.ToString() ?? "0.0.0";
}
