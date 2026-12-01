namespace AgroLens.Vision.Infrastructure.Detection;

public sealed record OnnxYoloOptions(string ModelPath, int IntraOpNumThreads, double MinConfidence);
