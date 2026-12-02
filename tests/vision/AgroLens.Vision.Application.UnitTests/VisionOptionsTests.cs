using Xunit;

namespace AgroLens.Vision.Application.UnitTests;

public class VisionOptionsTests
{
    private static readonly string[] DefaultClasses = ["cup", "potted plant", "vase"];

    [Fact]
    public void Validate_Defaults_Succeeds()
    {
        var result = new VisionOptions().Validate();

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void Defaults_Pilot_MatchesSpecSettings()
    {
        var options = new VisionOptions();

        Assert.Equal(60, options.StageTimeoutSeconds);
        Assert.Equal(3, options.MaxRetries);
        Assert.Equal(0.25, options.MinConfidence);
        Assert.Equal(DefaultClasses.Order(), options.Classes.Order());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Validate_NonPositiveStageTimeout_Fails(int seconds)
    {
        var result = new VisionOptions { StageTimeoutSeconds = seconds }.Validate();

        Assert.True(result.IsFailure);
        Assert.Equal("Validation.StageTimeoutSeconds", result.Error.Code);
    }

    [Fact]
    public void Validate_NegativeMaxRetries_Fails()
    {
        var result = new VisionOptions { MaxRetries = -1 }.Validate();

        Assert.True(result.IsFailure);
        Assert.Equal("Validation.MaxRetries", result.Error.Code);
    }

    [Fact]
    public void Validate_ZeroMaxRetries_Succeeds()
    {
        var result = new VisionOptions { MaxRetries = 0 }.Validate();

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void Validate_EmptyClasses_Fails()
    {
        var result = new VisionOptions { Classes = [] }.Validate();

        Assert.True(result.IsFailure);
        Assert.Equal("Validation.Classes", result.Error.Code);
    }

    [Fact]
    public void Validate_BlankClassName_Fails()
    {
        var result = new VisionOptions { Classes = ["cup", " "] }.Validate();

        Assert.True(result.IsFailure);
        Assert.Equal("Validation.Classes", result.Error.Code);
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(1.01)]
    [InlineData(double.NaN)]
    public void Validate_MinConfidenceOutsideUnitInterval_Fails(double confidence)
    {
        var result = new VisionOptions { MinConfidence = confidence }.Validate();

        Assert.True(result.IsFailure);
        Assert.Equal("Validation.MinConfidence", result.Error.Code);
    }
}
