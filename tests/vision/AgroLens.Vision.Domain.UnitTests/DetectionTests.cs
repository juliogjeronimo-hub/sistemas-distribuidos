using AgroLens.Vision.Domain.Analyses;
using Xunit;

namespace AgroLens.Vision.Domain.UnitTests;

public sealed class DetectionTests
{
    [Fact]
    public void Create_ValidValues_Succeeds()
    {
        var result = Detection.Create("cup", 0.87, 10, 20, 50, 60);

        Assert.True(result.IsSuccess);
        Assert.Equal("cup", result.Value.ClassName);
        Assert.Equal(0.87, result.Value.Confidence);
        Assert.Equal(50, result.Value.Width);
    }

    [Fact]
    public void Create_BlankClassName_Fails()
    {
        var result = Detection.Create(" ", 0.9, 0, 0, 10, 10);

        Assert.True(result.IsFailure);
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(1.01)]
    [InlineData(double.NaN)]
    public void Create_ConfidenceOutOfRange_Fails(double confidence)
    {
        var result = Detection.Create("cup", confidence, 0, 0, 10, 10);

        Assert.True(result.IsFailure);
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(10, 0)]
    [InlineData(-1, 10)]
    public void Create_NonPositiveBoundingBoxSize_Fails(double width, double height)
    {
        var result = Detection.Create("cup", 0.9, 0, 0, width, height);

        Assert.True(result.IsFailure);
    }
}
