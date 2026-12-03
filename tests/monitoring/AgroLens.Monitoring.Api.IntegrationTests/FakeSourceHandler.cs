using System.Net;
using System.Text;

namespace AgroLens.Monitoring.Api.IntegrationTests;

public sealed class FakeSourceHandler(string okBody) : HttpMessageHandler
{
    public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

    public string? LastAuthorization { get; private set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        LastAuthorization = request.Headers.Authorization?.ToString();

        var response = new HttpResponseMessage(Status);
        if (Status == HttpStatusCode.OK)
        {
            response.Content = new StringContent(okBody, Encoding.UTF8, "application/json");
        }

        return Task.FromResult(response);
    }
}
