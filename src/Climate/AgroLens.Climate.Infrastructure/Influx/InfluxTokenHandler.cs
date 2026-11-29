using System.Net.Http.Headers;
using Microsoft.Extensions.Options;

namespace AgroLens.Climate.Infrastructure.Influx;

public sealed class InfluxTokenHandler(IOptions<InfluxOptions> options) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        request.Headers.Authorization = new AuthenticationHeaderValue("Token", options.Value.Token);
        return base.SendAsync(request, cancellationToken);
    }
}
