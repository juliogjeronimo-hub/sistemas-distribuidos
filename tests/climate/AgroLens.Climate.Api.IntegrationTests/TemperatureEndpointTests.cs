using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Xunit;

namespace AgroLens.Climate.Api.IntegrationTests;

public sealed class TemperatureEndpointTests(ClimateApiFactory factory) : IClassFixture<ClimateApiFactory>
{
    private const string AllScopes = "images.read climate.read monitoring.read";

    private static string RangeUrl(DateTimeOffset from, DateTimeOffset to) =>
        $"/v1/temperatures?from={Uri.EscapeDataString(from.ToString("O", CultureInfo.InvariantCulture))}" +
        $"&to={Uri.EscapeDataString(to.ToString("O", CultureInfo.InvariantCulture))}";

    private static readonly string ValidUrl = RangeUrl(
        ClimateApiFactory.SeriesStart.AddHours(-1), ClimateApiFactory.SeriesStart.AddHours(1));

    private async Task<HttpResponseMessage> GetAsync(string url, string? token)
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return await client.SendAsync(request);
    }

    [Fact]
    public async Task GetTemperatures_WithSeededSeries_ReturnsReadingsOrderedByTime()
    {
        var token = ClimateApiFactory.CreateToken(AllScopes, "viewer");

        using var response = await GetAsync(ValidUrl, token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var readings = json.RootElement.GetProperty("readings").EnumerateArray().ToList();
        Assert.Equal(3, readings.Count);
        Assert.Equal(20.5m, readings[0].GetProperty("value").GetDecimal());
        Assert.Equal(22.5m, readings[2].GetProperty("value").GetDecimal());
    }

    [Fact]
    public async Task GetTemperatures_WithInvertedRange_ReturnsBadRequest()
    {
        var token = ClimateApiFactory.CreateToken(AllScopes, "viewer");
        var url = RangeUrl(ClimateApiFactory.SeriesStart.AddHours(1), ClimateApiFactory.SeriesStart);

        using var response = await GetAsync(url, token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("anonymous", HttpStatusCode.Unauthorized)]
    [InlineData("viewer", HttpStatusCode.OK)]
    [InlineData("uploader", HttpStatusCode.Forbidden)]
    [InlineData("viewer-without-scope", HttpStatusCode.Forbidden)]
    public async Task GetTemperatures_WithIdentity_ReturnsExpectedStatus(string identity, HttpStatusCode expected)
    {
        var token = identity switch
        {
            "anonymous" => null,
            "viewer" => ClimateApiFactory.CreateToken(AllScopes, "viewer"),
            "uploader" => ClimateApiFactory.CreateToken("images.read images.write", "uploader"),
            _ => ClimateApiFactory.CreateToken("images.read", "viewer"),
        };

        using var response = await GetAsync(ValidUrl, token);

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task HealthLive_WithoutToken_ReturnsOk()
    {
        using var response = await GetAsync("/health/live", token: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
