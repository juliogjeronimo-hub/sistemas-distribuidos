using AgroLens.Monitoring.Application.Abstractions;

namespace AgroLens.Monitoring.Infrastructure.Http;

public sealed class CallerContextHandler(ICallerContext caller) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (caller.AuthorizationHeader is { Length: > 0 } authorization)
        {
            request.Headers.TryAddWithoutValidation("Authorization", authorization);
        }

        request.Headers.TryAddWithoutValidation("X-Correlation-Id", caller.CorrelationId);
        return base.SendAsync(request, cancellationToken);
    }
}
