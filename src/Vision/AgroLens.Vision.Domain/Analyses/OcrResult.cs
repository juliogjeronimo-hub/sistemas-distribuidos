using AgroLens.Vision.Domain.Common;

namespace AgroLens.Vision.Domain.Analyses;

public sealed class OcrResult
{
    private OcrResult(string text, string languages, long durationMs)
    {
        Text = text;
        Languages = languages;
        DurationMs = durationMs;
    }

    public string Text { get; }

    public string Languages { get; }

    public long DurationMs { get; }

    public static Result<OcrResult> Create(string text, string languages, long durationMs)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (string.IsNullOrWhiteSpace(languages))
        {
            return Error.Validation(nameof(Languages), "Languages is required.");
        }

        if (durationMs < 0)
        {
            return Error.Validation(nameof(DurationMs), "DurationMs must not be negative.");
        }

        return new OcrResult(text, languages, durationMs);
    }
}
