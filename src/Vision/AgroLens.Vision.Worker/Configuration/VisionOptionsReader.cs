using AgroLens.Vision.Application;

namespace AgroLens.Vision.Worker.Configuration;

internal static class VisionOptionsReader
{
    public static VisionOptions Read(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var defaults = new VisionOptions();
        return defaults with
        {
            StageTimeoutSeconds = configuration.GetValue("Vision:StageTimeoutSeconds", defaults.StageTimeoutSeconds),
            MaxRetries = configuration.GetValue("Vision:MaxRetries", defaults.MaxRetries),
            Classes = configuration.GetSection("Vision:Classes").Get<string[]>() ?? defaults.Classes,
            MinConfidence = configuration.GetValue("Vision:MinConfidence", defaults.MinConfidence),
        };
    }
}
