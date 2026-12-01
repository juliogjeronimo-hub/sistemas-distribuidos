using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using AgroLens.Climate.Application.Abstractions;
using AgroLens.Climate.Domain.Common;
using AgroLens.Climate.Domain.Temperatures;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Polly.CircuitBreaker;
using Polly.Timeout;

namespace AgroLens.Climate.Infrastructure.Influx;

public sealed partial class InfluxV2TemperatureReader(
    HttpClient http,
    IOptions<InfluxOptions> options,
    ILogger<InfluxV2TemperatureReader> logger) : ITemperatureReader
{
    public async Task<Result<IReadOnlyList<TemperatureReading>>> ReadAsync(
        TimeRange range, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(range);

        var settings = options.Value;
        var uri = new Uri($"api/v2/query?org={Uri.EscapeDataString(settings.Org)}", UriKind.Relative);
        using var request = new HttpRequestMessage(HttpMethod.Post, uri)
        {
            Content = new StringContent(BuildFlux(settings, range), Encoding.UTF8, "application/vnd.flux"),
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/csv"));

        try
        {
            using var response = await http.SendAsync(request, ct).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            var csv = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            return Result.Ok(InfluxCsvParser.Parse(csv, settings.SensorTag));
        }
        catch (Exception ex) when (ex is BrokenCircuitException or TimeoutRejectedException
            or HttpRequestException or FormatException
            or OperationCanceledException && !ct.IsCancellationRequested)
        {
            LogQueryFailed(ex.GetType().Name, ex.Message);
            return Error.SourceUnavailable;
        }
    }

    internal static string BuildFlux(InfluxOptions settings, TimeRange range)
    {
        var start = range.From.UtcDateTime.ToString("O", CultureInfo.InvariantCulture);
        var stop = range.To.UtcDateTime.ToString("O", CultureInfo.InvariantCulture);

        return $"""
            from(bucket: "{settings.Bucket}")
              |> range(start: {start}, stop: {stop})
              |> filter(fn: (r) => r._measurement == "{settings.Measurement}" and r._field == "{settings.Field}")
              |> keep(columns: ["_time", "_value", "{settings.SensorTag}"])
              |> group()
              |> sort(columns: ["_time"])
            """;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "InfluxDB query failed: {Kind}: {Reason}")]
    private partial void LogQueryFailed(string kind, string reason);
}
