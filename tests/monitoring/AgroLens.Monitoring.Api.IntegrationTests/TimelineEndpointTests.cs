using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Xunit;

namespace AgroLens.Monitoring.Api.IntegrationTests;

public sealed class TimelineEndpointTests(MonitoringApiFactory factory) : IClassFixture<MonitoringApiFactory>
{
    private const string ViewerScopes = "images.read climate.read monitoring.read";
    private const string TimelineUrl = "/v1/timeline?from=2026-11-10T17:00:00Z&to=2026-11-10T18:00:00Z";

    private static readonly string ViewerToken = MonitoringApiFactory.CreateToken(ViewerScopes, "viewer");

    private async Task<HttpResponseMessage> GetAsync(string? token, string url = TimelineUrl)
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return await client.SendAsync(request);
    }

    private void SetSources(HttpStatusCode climate, HttpStatusCode images)
    {
        factory.Climate.Status = climate;
        factory.Images.Status = images;
    }

    [Fact]
    public async Task GetTimeline_BothSourcesOk_ReturnsMatchedTimelineAndForwardsToken()
    {
        SetSources(HttpStatusCode.OK, HttpStatusCode.OK);

        using var response = await GetAsync(ViewerToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = json.RootElement;
        Assert.Equal("ok", root.GetProperty("sources").GetProperty("climate").GetString());
        Assert.Equal("ok", root.GetProperty("sources").GetProperty("images").GetString());
        Assert.Equal(1, root.GetProperty("temperatures").GetArrayLength());
        var image = Assert.Single(root.GetProperty("images").EnumerateArray().ToList());
        Assert.Equal(180, image.GetProperty("nearestReading").GetProperty("deltaSeconds").GetDouble());
        Assert.Equal($"Bearer {ViewerToken}", factory.Climate.LastAuthorization);
        Assert.Equal($"Bearer {ViewerToken}", factory.Images.LastAuthorization);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, HttpStatusCode.OK, "unavailable", "ok")]
    [InlineData(HttpStatusCode.OK, HttpStatusCode.ServiceUnavailable, "ok", "unavailable")]
    public async Task GetTimeline_OneSourceFails_ReturnsDegradedOk(
        HttpStatusCode climate, HttpStatusCode images, string expectedClimate, string expectedImages)
    {
        SetSources(climate, images);

        using var response = await GetAsync(ViewerToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var sources = json.RootElement.GetProperty("sources");
        Assert.Equal(expectedClimate, sources.GetProperty("climate").GetString());
        Assert.Equal(expectedImages, sources.GetProperty("images").GetString());
        Assert.Equal(expectedImages == "ok" ? 1 : 0, json.RootElement.GetProperty("images").GetArrayLength());
        Assert.Equal(expectedClimate == "ok" ? 1 : 0, json.RootElement.GetProperty("temperatures").GetArrayLength());
    }

    [Fact]
    public async Task GetTimeline_BothSourcesFail_ReturnsServiceUnavailable()
    {
        SetSources(HttpStatusCode.InternalServerError, HttpStatusCode.InternalServerError);

        using var response = await GetAsync(ViewerToken);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task GetTimeline_SourceReturnsForbidden_PropagatesForbidden()
    {
        SetSources(HttpStatusCode.Forbidden, HttpStatusCode.OK);

        using var response = await GetAsync(ViewerToken);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [InlineData("anonymous", HttpStatusCode.Unauthorized)]
    [InlineData("viewer", HttpStatusCode.OK)]
    [InlineData("uploader", HttpStatusCode.Forbidden)]
    [InlineData("viewer-without-scope", HttpStatusCode.Forbidden)]
    public async Task GetTimeline_WithIdentity_ReturnsExpectedStatus(string identity, HttpStatusCode expected)
    {
        SetSources(HttpStatusCode.OK, HttpStatusCode.OK);
        var token = identity switch
        {
            "anonymous" => null,
            "viewer" => ViewerToken,
            "uploader" => MonitoringApiFactory.CreateToken("images.read images.write", "uploader"),
            _ => MonitoringApiFactory.CreateToken("images.read climate.read", "viewer"),
        };

        using var response = await GetAsync(token);

        Assert.Equal(expected, response.StatusCode);
    }
}
