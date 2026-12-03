using AgroLens.Monitoring.Application.Abstractions;
using AgroLens.Monitoring.Application.Abstractions.Messaging;
using AgroLens.Monitoring.Domain.Common;
using AgroLens.Monitoring.Domain.Timelines;

namespace AgroLens.Monitoring.Application.UseCases.Timelines;

public sealed class GetTimelineHandler(
    IClimateClient climate,
    IImagesClient images,
    MonitoringSettings settings) : IQueryHandler<GetTimelineQuery, TimelineResponse>
{
    private const string OkStatus = "ok";
    private const string UnavailableStatus = "unavailable";

    public async Task<Result<TimelineResponse>> HandleAsync(
        GetTimelineQuery query, CancellationToken ct = default)
    {
        var range = TimeRange.Create(query.From, query.To, settings.MaxRangeDays);
        if (range.IsFailure)
        {
            return range.Error;
        }

        Result<IReadOnlyList<TemperaturePoint>> climateResult;
        Result<ImagesSnapshot> imagesResult;

        if (settings.ParallelFetch)
        {
            var climateCall = climate.ReadAsync(range.Value, ct);
            var imagesCall = images.ReadAsync(range.Value, ct);
            await Task.WhenAll(climateCall, imagesCall);
            climateResult = await climateCall;
            imagesResult = await imagesCall;
        }
        else
        {
            climateResult = await climate.ReadAsync(range.Value, ct);
            imagesResult = await images.ReadAsync(range.Value, ct);
        }

        if (IsAuthFailure(climateResult))
        {
            return climateResult.Error;
        }

        if (IsAuthFailure(imagesResult))
        {
            return imagesResult.Error;
        }

        if (climateResult.IsFailure && imagesResult.IsFailure)
        {
            return Error.SourcesUnavailable;
        }

        var temperatures = climateResult.IsSuccess
            ? climateResult.Value
            : Array.Empty<TemperaturePoint>();
        var snapshot = imagesResult.IsSuccess
            ? imagesResult.Value
            : new ImagesSnapshot([], false);

        var matched = TemporalMatcher.Build(
            temperatures,
            snapshot.Images.Select(image => new TimelineImage(image.Id, image.CapturedAt)),
            TimeSpan.FromMinutes(settings.MatchToleranceMinutes));

        var summaries = snapshot.Images.ToDictionary(image => image.Id);
        var views = matched.Images
            .Select(image => new TimelineImageView(summaries[image.Id], image.NearestReading))
            .ToList();

        return new TimelineResponse(
            range.Value.From,
            range.Value.To,
            new TimelineSources(StatusOf(climateResult), StatusOf(imagesResult)),
            matched.Temperatures,
            views,
            snapshot.Truncated);
    }

    private static bool IsAuthFailure<T>(Result<T> result) =>
        result.IsFailure
        && (result.Error == Error.SourceUnauthorized || result.Error == Error.SourceForbidden);

    private static string StatusOf<T>(Result<T> result) =>
        result.IsSuccess ? OkStatus : UnavailableStatus;
}
