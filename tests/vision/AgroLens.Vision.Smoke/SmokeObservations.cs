using AgroLens.Vision.Application.Ports;
using AgroLens.Vision.Domain.Common;

namespace AgroLens.Vision.Smoke;

internal sealed class SmokeObservations
{
    public IReadOnlyList<RawDetection> Detections { get; private set; } = [];

    public int OcrCalls { get; private set; }

    public string? OcrText { get; private set; }

    public void Reset()
    {
        Detections = [];
        OcrCalls = 0;
        OcrText = null;
    }

    public void RecordDetections(IReadOnlyList<RawDetection> detections) => Detections = detections;

    public void RecordOcrCall() => OcrCalls++;

    public void RecordOcrText(string text) => OcrText = text;
}

internal sealed class ObservingObjectDetector(IObjectDetector inner, SmokeObservations observations) : IObjectDetector
{
    public ModelInfo Model => inner.Model;

    public async Task<Result<IReadOnlyList<RawDetection>>> DetectAsync(
        Stream imageContent,
        CancellationToken cancellationToken)
    {
        var result = await inner.DetectAsync(imageContent, cancellationToken);
        if (result.IsSuccess)
        {
            observations.RecordDetections(result.Value);
        }

        return result;
    }
}

internal sealed class ObservingTextRecognizer(ITextRecognizer inner, SmokeObservations observations) : ITextRecognizer
{
    public async Task<Result<TextRecognition>> RecognizeAsync(Stream imageContent, CancellationToken cancellationToken)
    {
        observations.RecordOcrCall();
        var result = await inner.RecognizeAsync(imageContent, cancellationToken);
        if (result.IsSuccess)
        {
            observations.RecordOcrText(result.Value.Text);
        }

        return result;
    }
}
