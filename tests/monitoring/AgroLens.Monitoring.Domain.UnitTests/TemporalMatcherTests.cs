using AgroLens.Monitoring.Domain.Timelines;
using Xunit;

namespace AgroLens.Monitoring.Domain.UnitTests;

public sealed class TemporalMatcherTests
{
    private static readonly TimeSpan Tolerance = TimeSpan.FromMinutes(10);

    [Fact]
    public void Build_NoReadings_ReturnsImagesWithoutMatch()
    {
        var image = new TimelineImage(Guid.NewGuid(), At(14, 23));

        var timeline = TemporalMatcher.Build([], [image], Tolerance);

        Assert.Empty(timeline.Temperatures);
        Assert.Single(timeline.Images);
        Assert.Null(timeline.Images[0].NearestReading);
    }

    [Fact]
    public void Build_NoImages_ReturnsSortedReadingsAndNoImages()
    {
        var readings = new[] { Reading(14, 30), Reading(14, 20) };

        var timeline = TemporalMatcher.Build(readings, [], Tolerance);

        Assert.Empty(timeline.Images);
        Assert.Equal(At(14, 20), timeline.Temperatures[0].Timestamp);
        Assert.Equal(At(14, 30), timeline.Temperatures[1].Timestamp);
    }

    [Fact]
    public void Build_ImageBetweenReadings_MatchesNearestAndReportsDeltaSeconds()
    {
        var readings = new[] { Reading(14, 30), Reading(14, 20) };
        var image = new TimelineImage(Guid.NewGuid(), At(14, 23));

        var timeline = TemporalMatcher.Build(readings, [image], Tolerance);

        var match = timeline.Images[0].NearestReading;
        Assert.NotNull(match);
        Assert.Equal(At(14, 20), match.Reading.Timestamp);
        Assert.Equal(180, match.DeltaSeconds);
    }

    [Fact]
    public void Build_EqualDistanceToTwoReadings_PicksEarlierReading()
    {
        var readings = new[] { Reading(14, 0), Reading(14, 10) };
        var image = new TimelineImage(Guid.NewGuid(), At(14, 5));

        var timeline = TemporalMatcher.Build(readings, [image], Tolerance);

        var match = timeline.Images[0].NearestReading;
        Assert.NotNull(match);
        Assert.Equal(At(14, 0), match.Reading.Timestamp);
        Assert.Equal(300, match.DeltaSeconds);
    }

    [Fact]
    public void Build_DistanceBeyondTolerance_ReturnsNullMatch()
    {
        var readings = new[] { Reading(14, 0) };
        var image = new TimelineImage(Guid.NewGuid(), At(14, 11));

        var timeline = TemporalMatcher.Build(readings, [image], Tolerance);

        Assert.Null(timeline.Images[0].NearestReading);
    }

    [Fact]
    public void Build_DistanceExactlyAtTolerance_Matches()
    {
        var readings = new[] { Reading(14, 0) };
        var image = new TimelineImage(Guid.NewGuid(), At(14, 10));

        var timeline = TemporalMatcher.Build(readings, [image], Tolerance);

        Assert.NotNull(timeline.Images[0].NearestReading);
        Assert.Equal(600, timeline.Images[0].NearestReading!.DeltaSeconds);
    }

    [Fact]
    public void Build_ImageBeforeFirstReadingWithinTolerance_MatchesFirstReading()
    {
        var readings = new[] { Reading(14, 0) };
        var image = new TimelineImage(Guid.NewGuid(), At(13, 55));

        var timeline = TemporalMatcher.Build(readings, [image], Tolerance);

        var match = timeline.Images[0].NearestReading;
        Assert.NotNull(match);
        Assert.Equal(At(14, 0), match.Reading.Timestamp);
        Assert.Equal(300, match.DeltaSeconds);
    }

    [Fact]
    public void Build_ImageBeforeFirstReadingOutsideTolerance_ReturnsNullMatch()
    {
        var readings = new[] { Reading(14, 0) };
        var image = new TimelineImage(Guid.NewGuid(), At(13, 30));

        var timeline = TemporalMatcher.Build(readings, [image], Tolerance);

        Assert.Null(timeline.Images[0].NearestReading);
    }

    [Fact]
    public void Build_UnsortedImages_ReturnsImagesOrderedByCapturedAt()
    {
        var later = new TimelineImage(Guid.NewGuid(), At(15, 0));
        var earlier = new TimelineImage(Guid.NewGuid(), At(14, 0));

        var timeline = TemporalMatcher.Build([Reading(14, 0)], [later, earlier], Tolerance);

        Assert.Equal(earlier.Id, timeline.Images[0].Id);
        Assert.Equal(later.Id, timeline.Images[1].Id);
    }

    [Fact]
    public void Build_NegativeTolerance_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            TemporalMatcher.Build([], [], TimeSpan.FromMinutes(-1)));
    }

    private static DateTimeOffset At(int hour, int minute) =>
        new(2026, 11, 10, hour + 3, minute, 0, TimeSpan.Zero);

    private static TemperaturePoint Reading(int hour, int minute) =>
        new(At(hour, minute), 27.4m, "greenhouse-1");
}
