using AgroLens.Climate.Domain.Temperatures;
using Xunit;

namespace AgroLens.Climate.Domain.UnitTests;

public sealed class TimeRangeTests
{
    private static readonly DateTimeOffset Start = new(2026, 11, 10, 14, 0, 0, TimeSpan.FromHours(-3));

    [Fact]
    public void Create_ValidRange_NormalizesToUtc()
    {
        var result = TimeRange.Create(Start, Start.AddHours(1), 31);

        Assert.True(result.IsSuccess);
        Assert.Equal(TimeSpan.Zero, result.Value.From.Offset);
        Assert.Equal(new DateTimeOffset(2026, 11, 10, 17, 0, 0, TimeSpan.Zero), result.Value.From);
        Assert.Equal(new DateTimeOffset(2026, 11, 10, 18, 0, 0, TimeSpan.Zero), result.Value.To);
    }

    [Fact]
    public void Create_MissingBound_Fails()
    {
        Assert.True(TimeRange.Create(null, Start, 31).IsFailure);
        Assert.True(TimeRange.Create(Start, null, 31).IsFailure);
    }

    [Fact]
    public void Create_FromEqualOrAfterTo_Fails()
    {
        Assert.True(TimeRange.Create(Start, Start, 31).IsFailure);
        Assert.True(TimeRange.Create(Start.AddHours(1), Start, 31).IsFailure);
    }

    [Fact]
    public void Create_ExactlyMaxDays_Succeeds()
    {
        Assert.True(TimeRange.Create(Start, Start.AddDays(31), 31).IsSuccess);
    }

    [Fact]
    public void Create_BeyondMaxDays_Fails()
    {
        Assert.True(TimeRange.Create(Start, Start.AddDays(31).AddTicks(1), 31).IsFailure);
    }
}
