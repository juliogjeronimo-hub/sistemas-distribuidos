using AgroLens.Vision.Domain.Common;

namespace AgroLens.Vision.Application.Ports;

public interface ITextRecognizer
{
    Task<Result<TextRecognition>> RecognizeAsync(Stream imageContent, CancellationToken cancellationToken);
}

public sealed record TextRecognition(string Text, string Languages, long DurationMs);
