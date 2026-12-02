using AgroLens.Vision.Application.Ports;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.ML.OnnxRuntime;

namespace AgroLens.Vision.Infrastructure.Detection;

internal sealed partial class ModelLoadingService(
    IServiceProvider services,
    ModelLoadState state,
    ILogger<ModelLoadingService> logger) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            _ = services.GetRequiredService<IObjectDetector>();
            state.MarkLoaded();
        }
        catch (Exception ex) when (ex is OnnxRuntimeException or IOException or InvalidOperationException)
        {
            LogModelLoadFailed(logger, ex);
            state.MarkFailed(ex.Message);
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(Level = LogLevel.Critical, Message = "YOLO model could not be loaded; the consumer will not start")]
    private static partial void LogModelLoadFailed(ILogger logger, Exception exception);
}
