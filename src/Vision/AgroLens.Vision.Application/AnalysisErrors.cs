using AgroLens.Vision.Domain.Common;

namespace AgroLens.Vision.Application;

public static class AnalysisErrors
{
    public const string ImageNotFoundCode = "Image.NotFound";
    public const string ImageUnreadableCode = "Image.Unreadable";
    public const string ImageUndecodableCode = "Image.Undecodable";
    public const string DetectionFailedCode = "Detect.Failed";
    public const string InvalidResultCode = "Analysis.InvalidResult";
    public const string OcrProcessNotStartedCode = "Ocr.ProcessNotStarted";
    public const string OcrFailedCode = "Ocr.Failed";
    public const string OcrTimeoutCode = "Ocr.Timeout";
    public const string StageTimeoutCode = "Stage.Timeout";
    public const string UnexpectedCode = "Stage.Unexpected";
    public const string ImageAlreadyAnalyzedCode = "Analysis.ImageAlreadyAnalyzed";

    private static readonly HashSet<string> PermanentCodes =
    [
        ImageNotFoundCode,
        ImageUnreadableCode,
        ImageUndecodableCode,
        InvalidResultCode,
        OcrProcessNotStartedCode,
        ImageAlreadyAnalyzedCode,
    ];

    public static Error ImageNotFound(string storageKey) =>
        new(ImageNotFoundCode, $"Image file '{storageKey}' was not found.");

    public static Error ImageUnreadable(string storageKey, string detail) =>
        new(ImageUnreadableCode, $"Image file '{storageKey}' could not be read: {detail}");

    public static Error ImageUndecodable(string detail) =>
        new(ImageUndecodableCode, $"Image content could not be decoded: {detail}");

    public static Error DetectionFailed(string detail) =>
        new(DetectionFailedCode, $"Object detection failed: {detail}");

    public static Error InvalidResult(string detail) =>
        new(InvalidResultCode, $"Analysis result is invalid: {detail}");

    public static Error OcrProcessNotStarted(string executablePath, string detail) =>
        new(OcrProcessNotStartedCode, $"Could not start '{executablePath}': {detail}");

    public static Error OcrFailed(int exitCode, string stderr) =>
        new(OcrFailedCode, $"Tesseract exited with code {exitCode}: {stderr}");

    public static Error OcrTimeout(TimeSpan timeout) =>
        new(OcrTimeoutCode, $"Tesseract did not finish within {timeout.TotalSeconds:0.#} seconds.");

    public static Error StageTimeout(TimeSpan timeout) =>
        new(StageTimeoutCode, $"Stage did not finish within {timeout.TotalSeconds:0.#} seconds.");

    public static Error Unexpected(string detail) =>
        new(UnexpectedCode, $"Unexpected stage failure: {detail}");

    public static Error ImageAlreadyAnalyzed() =>
        new(ImageAlreadyAnalyzedCode, "The image already has an analysis.");

    /// <summary>
    /// Unknown codes are transient, so MaxRetries bounds how long they can repeat.
    /// </summary>
    public static bool IsPermanent(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return PermanentCodes.Contains(error.Code);
    }
}
