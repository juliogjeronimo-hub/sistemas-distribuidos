using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AgroLens.Monitoring.Domain.Common;
using Polly.CircuitBreaker;
using Polly.Timeout;

namespace AgroLens.Monitoring.Infrastructure.Http;

internal static class UpstreamHttp
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static async Task<Result<T>> GetJsonAsync<T>(HttpClient http, string relativeUrl, CancellationToken ct)
        where T : class
    {
        try
        {
            using var response = await http.GetAsync(relativeUrl, ct);
            if (!response.IsSuccessStatusCode)
            {
                return ErrorFor(response.StatusCode);
            }

            var body = await response.Content.ReadFromJsonAsync<T>(JsonOptions, ct);
            if (body is null)
            {
                return Error.SourceUnavailable;
            }

            return body;
        }
        catch (Exception ex) when (IsTransportFailure(ex))
        {
            return Error.SourceUnavailable;
        }
    }

    public static string Query(DateTimeOffset from, DateTimeOffset to) =>
        $"from={Format(from)}&to={Format(to)}";

    private static Error ErrorFor(HttpStatusCode status) => status switch
    {
        HttpStatusCode.Unauthorized => Error.SourceUnauthorized,
        HttpStatusCode.Forbidden => Error.SourceForbidden,
        _ => Error.SourceUnavailable,
    };

    private static bool IsTransportFailure(Exception ex) =>
        ex is HttpRequestException
            or TimeoutRejectedException
            or BrokenCircuitException
            or JsonException;

    private static string Format(DateTimeOffset value) =>
        Uri.EscapeDataString(value.ToString("O", CultureInfo.InvariantCulture));
}
