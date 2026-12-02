using System.Diagnostics;
using System.Text;
using AgroLens.Vision.Application;
using AgroLens.Vision.Infrastructure.Ocr;
using Xunit;

namespace AgroLens.Vision.Infrastructure.UnitTests;

public sealed class TesseractCliRecognizerTests
{
    private static readonly string FakeExecutable = Path.Combine(AppContext.BaseDirectory, "FakeTesseract.exe");
    private static readonly string[] ExpectedPassedArguments = ["stdout", "-l", "por+eng"];

    [Fact]
    public async Task RecognizeAsync_ValidInput_PassesInputPathStdoutAndLanguagesAsArguments()
    {
        var recognizer = CreateRecognizer(languages: "por+eng");

        var result = await recognizer.RecognizeAsync(Directive("echo-args"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var lines = result.Value.Text.Split('\n');
        Assert.Equal(4, lines.Length);
        Assert.EndsWith(".img", lines[0]);
        Assert.Equal(ExpectedPassedArguments, lines[1..]);
        Assert.Equal("por+eng", result.Value.Languages);
    }

    [Fact]
    public async Task RecognizeAsync_LanguagesWithShellMetacharacters_PassesThemAsSingleArgument()
    {
        var recognizer = CreateRecognizer(languages: "por&echo injected");

        var result = await recognizer.RecognizeAsync(Directive("echo-args"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var lines = result.Value.Text.Split('\n');
        Assert.Equal(4, lines.Length);
        Assert.Equal("por&echo injected", lines[3]);
    }

    [Fact]
    public async Task RecognizeAsync_Utf8Stdout_ReturnsDecodedText()
    {
        const string expected = "Ferrugem: 3 manchas em folhas, ção, ÇÃ e é";

        var result = await CreateRecognizer().RecognizeAsync(Directive($"text:{expected}"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(expected, result.Value.Text);
    }

    [Fact]
    public async Task RecognizeAsync_EmptyStdout_ReturnsSuccessWithEmptyText()
    {
        var result = await CreateRecognizer().RecognizeAsync(Directive("empty"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(string.Empty, result.Value.Text);
    }

    [Fact]
    public async Task RecognizeAsync_ZeroExitWithStderr_ReturnsStdoutAndIgnoresStderr()
    {
        var result = await CreateRecognizer().RecognizeAsync(Directive("stderr-ok:texto reconhecido"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("texto reconhecido", result.Value.Text);
    }

    [Fact]
    public async Task RecognizeAsync_NonZeroExit_ReturnsOcrFailedWithExitCodeAndStderr()
    {
        var result = await CreateRecognizer().RecognizeAsync(Directive("fail:3:Error opening data file"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(AnalysisErrors.OcrFailedCode, result.Error.Code);
        Assert.Contains("code 3", result.Error.Message);
        Assert.Contains("Error opening data file", result.Error.Message);
    }

    [Fact]
    public async Task RecognizeAsync_MissingExecutable_ReturnsPermanentOcrProcessNotStarted()
    {
        var missing = Path.Combine(AppContext.BaseDirectory, "missing-tesseract-" + Guid.CreateVersion7() + ".exe");
        var recognizer = CreateRecognizer(executable: missing);

        var result = await recognizer.RecognizeAsync(Directive("empty"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(AnalysisErrors.OcrProcessNotStartedCode, result.Error.Code);
        Assert.True(AnalysisErrors.IsPermanent(result.Error));
    }

    [Fact]
    public async Task RecognizeAsync_ProcessExceedsTimeout_ReturnsOcrTimeoutWithoutWaitingForProcess()
    {
        var recognizer = CreateRecognizer(timeout: TimeSpan.FromMilliseconds(500));
        var stopwatch = Stopwatch.StartNew();

        var result = await recognizer.RecognizeAsync(Directive("sleep"), CancellationToken.None);

        stopwatch.Stop();
        Assert.True(result.IsFailure);
        Assert.Equal(AnalysisErrors.OcrTimeoutCode, result.Error.Code);
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(30));
    }

    [Fact]
    public async Task RecognizeAsync_Completed_RemovesTemporaryInputFile()
    {
        var result = await CreateRecognizer().RecognizeAsync(Directive("echo-args"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var inputPath = result.Value.Text.Split('\n')[0];
        Assert.False(File.Exists(inputPath));
    }

    private static TesseractCliRecognizer CreateRecognizer(
        string? executable = null,
        string languages = "por+eng",
        TimeSpan? timeout = null) =>
        new(
            new TesseractOptions(executable ?? FakeExecutable, languages, timeout ?? TimeSpan.FromSeconds(30)),
            TimeProvider.System);

    private static MemoryStream Directive(string directive) =>
        new(Encoding.UTF8.GetBytes(directive + "\n"));
}
