using AgroLens.Vision.Application.Ports;
using AgroLens.Vision.Domain.Analyses;
using AgroLens.Vision.Domain.Common;

namespace AgroLens.Vision.Application.Pipeline;

public interface IImageAnalysisPipeline
{
    Task<PipelineResult> RunAsync(string storageKey, CancellationToken cancellationToken);
}

public sealed class ImageAnalysisPipeline(
    IImageFileReader fileReader,
    IImageDecodeVerifier decodeVerifier,
    IObjectDetector objectDetector,
    ITextRecognizer textRecognizer,
    DetectionPolicy detectionPolicy,
    StageRunner stages) : IImageAnalysisPipeline
{
    public async Task<PipelineResult> RunAsync(string storageKey, CancellationToken cancellationToken)
    {
        var loaded = await stages.RunAsync(
            AnalysisFailureStage.Load,
            token => fileReader.OpenReadAsync(storageKey, token),
            cancellationToken);
        if (!loaded.IsSuccess)
        {
            return PipelineResult.Failed(loaded.Failure);
        }

        await using var image = loaded.Value;

        var decoded = await stages.RunCheckAsync(
            AnalysisFailureStage.Decode,
            token => decodeVerifier.VerifyAsync(Rewind(image), token),
            cancellationToken);
        if (!decoded.IsSuccess)
        {
            return PipelineResult.Failed(decoded.Failure);
        }

        var detected = await stages.RunAsync(
            AnalysisFailureStage.Detect,
            token => objectDetector.DetectAsync(Rewind(image), token),
            cancellationToken);
        if (!detected.IsSuccess)
        {
            return PipelineResult.Failed(detected.Failure);
        }

        var detections = ToDomain(detected.Value);
        if (detections.IsFailure)
        {
            return PipelineResult.Failed(
                new StageFailure(AnalysisFailureStage.Detect, AnalysisErrors.InvalidResult(detections.Error.Message)));
        }

        // OCR only runs when a detection passes the Vision:Classes and MinConfidence filter; otherwise the photo has no target.
        TextRecognition? text = null;
        if (detections.Value.Any(detectionPolicy.Accepts))
        {
            var recognized = await stages.RunAsync(
                AnalysisFailureStage.Ocr,
                token => textRecognizer.RecognizeAsync(Rewind(image), token),
                cancellationToken);
            if (!recognized.IsSuccess)
            {
                return PipelineResult.Failed(recognized.Failure);
            }

            text = recognized.Value;
        }

        return PipelineResult.Succeeded(new PipelineOutput(
            detections.Value,
            objectDetector.Model,
            detected.ElapsedMs,
            text));
    }

    private static Result<IReadOnlyList<Detection>> ToDomain(IReadOnlyList<RawDetection> raw)
    {
        var detections = new List<Detection>(raw.Count);
        foreach (var item in raw)
        {
            var detection = Detection.Create(item.ClassName, item.Confidence, item.X, item.Y, item.Width, item.Height);
            if (detection.IsFailure)
            {
                return detection.Error;
            }

            detections.Add(detection.Value);
        }

        return Result.Success<IReadOnlyList<Detection>>(detections);
    }

    private static Stream Rewind(Stream stream)
    {
        stream.Position = 0;
        return stream;
    }
}
