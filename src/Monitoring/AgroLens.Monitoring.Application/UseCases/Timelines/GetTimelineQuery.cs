using AgroLens.Monitoring.Application.Abstractions;
using AgroLens.Monitoring.Application.Abstractions.Messaging;
using AgroLens.Monitoring.Domain.Timelines;

namespace AgroLens.Monitoring.Application.UseCases.Timelines;

public sealed record GetTimelineQuery(DateTimeOffset? From, DateTimeOffset? To)
    : IQuery<TimelineResponse>;

public sealed record TimelineResponse(
    DateTimeOffset From,
    DateTimeOffset To,
    TimelineSources Sources,
    IReadOnlyList<TemperaturePoint> Temperatures,
    IReadOnlyList<TimelineImageView> Images,
    bool ImagesTruncated);

public sealed record TimelineSources(string Climate, string Images);

public sealed record TimelineImageView(ImageSummary Image, ReadingMatch? NearestReading);

public sealed record MonitoringSettings(
    int MatchToleranceMinutes = 10,
    int MaxImages = 200,
    int MaxRangeDays = 31,
    bool ParallelFetch = true);
