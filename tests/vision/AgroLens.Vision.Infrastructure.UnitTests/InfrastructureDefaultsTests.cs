using AgroLens.Vision.Application;
using AgroLens.Vision.Infrastructure.DependencyInjection;
using AgroLens.Vision.Infrastructure.Detection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AgroLens.Vision.Infrastructure.UnitTests;

public sealed class InfrastructureDefaultsTests
{
    [Fact]
    public void AddVisionInfrastructure_ModelPathNotConfigured_UsesContainerModelLocation()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Vision"] = "Host=localhost;Database=agrolens_vision_unit",
            })
            .Build();
        var services = new ServiceCollection();
        services.AddVisionInfrastructure(configuration, new VisionOptions());

        using var provider = services.BuildServiceProvider();
        var yoloOptions = provider.GetRequiredService<OnnxYoloOptions>();

        Assert.Equal("/app/models/yolov8n.onnx", yoloOptions.ModelPath);
    }
}
