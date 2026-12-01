using AgroLens.Vision.Domain.Analyses;
using Xunit;

namespace AgroLens.Vision.Domain.UnitTests;

public sealed class DetectionPolicyTests
{
    private static readonly string[] AllowedClasses = ["potted plant", "cup"];

    [Fact]
    public void Create_NoClasses_Fails()
    {
        var result = DetectionPolicy.Create([], 0.25);

        Assert.True(result.IsFailure);
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(1.1)]
    public void Create_MinConfidenceOutOfRange_Fails(double minConfidence)
    {
        var result = DetectionPolicy.Create(AllowedClasses, minConfidence);

        Assert.True(result.IsFailure);
    }

    [Fact]
    public void Accepts_AllowedClassAtOrAboveThreshold_ReturnsTrue()
    {
        var policy = DetectionPolicy.Create(AllowedClasses, 0.25).Value;
        var atThreshold = Detection.Create("cup", 0.25, 0, 0, 10, 10).Value;

        Assert.True(policy.Accepts(atThreshold));
    }

    [Fact]
    public void Accepts_BelowThreshold_ReturnsFalse()
    {
        var policy = DetectionPolicy.Create(AllowedClasses, 0.25).Value;
        var weak = Detection.Create("cup", 0.24, 0, 0, 10, 10).Value;

        Assert.False(policy.Accepts(weak));
    }

    [Fact]
    public void Accepts_ClassOutsideFilter_ReturnsFalse()
    {
        var policy = DetectionPolicy.Create(AllowedClasses, 0.25).Value;
        var dog = Detection.Create("dog", 0.99, 0, 0, 10, 10).Value;

        Assert.False(policy.Accepts(dog));
    }
}
