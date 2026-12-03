using AgroLens.Monitoring.Application.Abstractions;

namespace AgroLens.Monitoring.Api.Http;

// Singleton: the outbound handler chain outlives a request, so it reads the current request per call.
public sealed class HttpCallerContext(IHttpContextAccessor accessor) : ICallerContext
{
    private const string CorrelationHeader = "X-Correlation-Id";

    public string? AuthorizationHeader =>
        Request?.Headers.Authorization.ToString() is { Length: > 0 } value ? value : null;

    public string CorrelationId =>
        Request?.Headers[CorrelationHeader].ToString() is { Length: > 0 } value
            ? value
            : accessor.HttpContext?.TraceIdentifier ?? Guid.CreateVersion7().ToString();

    private Microsoft.AspNetCore.Http.HttpRequest? Request => accessor.HttpContext?.Request;
}
