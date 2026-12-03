using AgroLens.Monitoring.Application.Abstractions;
using AgroLens.Monitoring.Application.UseCases.Timelines;
using AgroLens.Monitoring.Domain.Common;
using AgroLens.Monitoring.Domain.Timelines;

namespace AgroLens.Monitoring.Infrastructure.Http;

public sealed class ImagesClient(HttpClient http, MonitoringSettings settings) : IImagesClient
{
    private const int PageSize = 100;

    public async Task<Result<ImagesSnapshot>> ReadAsync(TimeRange range, CancellationToken ct = default)
    {
        var images = new List<ImageSummary>();

        for (var page = 1; ; page++)
        {
            var url = $"v1/images?{UpstreamHttp.Query(range.From, range.To)}&page={page}&pageSize={PageSize}";
            var response = await UpstreamHttp.GetJsonAsync<ImagesPagePayload>(http, url, ct);
            if (response.IsFailure)
            {
                return response.Error;
            }

            var body = response.Value;
            images.AddRange(body.Items.Select(ToSummary));

            if (images.Count >= settings.MaxImages)
            {
                var truncated = body.TotalCount > settings.MaxImages;
                var capped = images.Take(settings.MaxImages).ToList();
                return new ImagesSnapshot(capped, truncated);
            }

            if (body.Items.Count == 0 || page * PageSize >= body.TotalCount)
            {
                return new ImagesSnapshot(images, false);
            }
        }
    }

    private static ImageSummary ToSummary(ImagePayload image) =>
        new(image.Id, image.CapturedAt, image.Status, $"/images/v1/images/{image.Id}/content");
}

public sealed record ImagesPagePayload(IReadOnlyList<ImagePayload> Items, int TotalCount);

public sealed record ImagePayload(Guid Id, DateTimeOffset CapturedAt, string Status);
