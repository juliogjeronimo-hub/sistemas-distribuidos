using AgroLens.Vision.Infrastructure.Detection;
using Xunit;

namespace AgroLens.Vision.Infrastructure.UnitTests;

public sealed class OnnxYoloOptionsTests
{
    [Fact]
    public void Model_VersionNotConfigured_UsesModelFileNameAsVersion()
    {
        var options = new OnnxYoloOptions("/models/yolov8n.onnx", 1, 0.25);

        Assert.Equal("yolov8n", options.Model.Name);
        Assert.Equal("yolov8n", options.Model.Version);
    }

    [Fact]
    public void Model_VersionConfigured_UsesConfiguredVersion()
    {
        var options = new OnnxYoloOptions("/models/yolov8n.onnx", 1, 0.25, "2026-04-01");

        Assert.Equal("yolov8n", options.Model.Name);
        Assert.Equal("2026-04-01", options.Model.Version);
    }

    [Fact]
    public void Model_BlankConfiguredVersion_FallsBackToModelFileName()
    {
        var options = new OnnxYoloOptions("/models/yolov8n.onnx", 1, 0.25, "   ");

        Assert.Equal("yolov8n", options.Model.Version);
    }
}
