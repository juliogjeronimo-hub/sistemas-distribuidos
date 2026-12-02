using AgroLens.Vision.Application.Ports;

namespace AgroLens.Vision.Infrastructure.Detection;

public sealed record OnnxYoloOptions(
    string ModelPath,
    int IntraOpNumThreads,
    double MinConfidence,
    string? ModelVersion = null)
{
    public ModelInfo Model
    {
        get
        {
            var name = Path.GetFileNameWithoutExtension(ModelPath);
            var version = string.IsNullOrWhiteSpace(ModelVersion) ? name : ModelVersion.Trim();
            return new ModelInfo(name, version);
        }
    }
}
