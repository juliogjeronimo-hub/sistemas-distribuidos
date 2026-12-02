using System.Reflection;
using AgroLens.Vision.Application.Pipeline;
using AgroLens.Vision.Domain.Analyses;
using AgroLens.Vision.Domain.Common;
using Xunit;

namespace AgroLens.Vision.Application.UnitTests;

public class AnalysisErrorMatrixTests
{
    public static IEnumerable<object[]> MatrixCases() =>
        MatrixEntries().Select(entry => new object[] { entry.Error, entry.Permanent });

    [Theory]
    [MemberData(nameof(MatrixCases))]
    public void IsPermanent_MatrixCode_MatchesClassification(Error error, bool permanent)
    {
        Assert.Equal(permanent, AnalysisErrors.IsPermanent(error));
    }

    [Fact]
    public void IsPermanent_UnknownCode_IsTransient()
    {
        var error = new Error("Something.Unmapped", "unmapped failure");

        Assert.False(AnalysisErrors.IsPermanent(error));
    }

    [Fact]
    public void IsPermanent_NullError_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => AnalysisErrors.IsPermanent(null!));
    }

    [Fact]
    public void Matrix_EveryErrorCodeConstant_IsClassified()
    {
        var declaredCodes = typeof(AnalysisErrors)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral && field.FieldType == typeof(string) && field.Name.EndsWith("Code", StringComparison.Ordinal))
            .Select(field => (string)field.GetRawConstantValue()!)
            .ToHashSet(StringComparer.Ordinal);

        var classifiedCodes = MatrixEntries().Select(entry => entry.Error.Code).ToHashSet(StringComparer.Ordinal);

        Assert.Equal(declaredCodes.OrderBy(code => code), classifiedCodes.OrderBy(code => code));
    }

    [Fact]
    public void StageFailure_PermanentCode_ReportsPermanent()
    {
        var failure = new StageFailure(AnalysisFailureStage.Load, AnalysisErrors.ImageNotFound("photo.jpg"));

        Assert.True(failure.IsPermanent);
        Assert.Equal(AnalysisFailureStage.Load, failure.Stage);
    }

    [Fact]
    public void StageFailure_EmptyMessage_UsesCodeAsReason()
    {
        var failure = new StageFailure(AnalysisFailureStage.Ocr, new Error(AnalysisErrors.OcrFailedCode, " "));

        Assert.Equal(AnalysisErrors.OcrFailedCode, failure.Reason);
        Assert.False(failure.IsPermanent);
    }

    private static IEnumerable<(Error Error, bool Permanent)> MatrixEntries()
    {
        yield return (AnalysisErrors.ImageNotFound("photo.jpg"), true);
        yield return (AnalysisErrors.ImageUnreadable("photo.jpg", "access denied"), true);
        yield return (AnalysisErrors.ImageUndecodable("invalid header"), true);
        yield return (AnalysisErrors.InvalidResult("box outside image"), true);
        yield return (AnalysisErrors.OcrProcessNotStarted("tesseract", "executable not found"), true);
        yield return (AnalysisErrors.ImageAlreadyAnalyzed(), true);
        yield return (AnalysisErrors.DetectionFailed("runtime error"), false);
        yield return (AnalysisErrors.OcrFailed(1, "unreadable input"), false);
        yield return (AnalysisErrors.OcrTimeout(TimeSpan.FromSeconds(5)), false);
        yield return (AnalysisErrors.StageTimeout(TimeSpan.FromSeconds(5)), false);
        yield return (AnalysisErrors.Unexpected("adapter threw"), false);
    }
}
