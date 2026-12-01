using AgroLens.Vision.Domain.Analyses;
using Xunit;

namespace AgroLens.Vision.Domain.UnitTests;

public sealed class OcrResultTests
{
    [Fact]
    public void Create_EmptyText_Succeeds()
    {
        var result = OcrResult.Create("", "por+eng", 0);

        Assert.True(result.IsSuccess);
        Assert.Equal(string.Empty, result.Value.Text);
    }

    [Fact]
    public void Create_BlankLanguages_Fails()
    {
        var result = OcrResult.Create("texto", " ", 10);

        Assert.True(result.IsFailure);
    }

    [Fact]
    public void Create_NegativeDuration_Fails()
    {
        var result = OcrResult.Create("texto", "por+eng", -1);

        Assert.True(result.IsFailure);
    }
}
