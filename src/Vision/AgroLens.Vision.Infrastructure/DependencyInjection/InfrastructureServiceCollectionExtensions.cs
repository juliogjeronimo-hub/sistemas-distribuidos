using AgroLens.BuildingBlocks.Messaging.Inbox;
using AgroLens.BuildingBlocks.Messaging.Outbox;
using AgroLens.Vision.Application;
using AgroLens.Vision.Application.Ports;
using AgroLens.Vision.Infrastructure.Data;
using AgroLens.Vision.Infrastructure.Detection;
using AgroLens.Vision.Infrastructure.Health;
using AgroLens.Vision.Infrastructure.Imaging;
using AgroLens.Vision.Infrastructure.Inbox;
using AgroLens.Vision.Infrastructure.Messaging;
using AgroLens.Vision.Infrastructure.Observability;
using AgroLens.Vision.Infrastructure.Ocr;
using AgroLens.Vision.Infrastructure.Outbox;
using AgroLens.Vision.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace AgroLens.Vision.Infrastructure.DependencyInjection;

public static class InfrastructureServiceCollectionExtensions
{
    public const string ReadinessTag = "ready";

    private static readonly TimeSpan BrokerCheckTimeout = TimeSpan.FromSeconds(3);

    public static IServiceCollection AddVisionInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        VisionOptions options)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(options);

        var connectionString = configuration.GetConnectionString("Vision")
            ?? throw new InvalidOperationException("Connection string 'Vision' not found in configuration.");

        services.TryAddSingleton(TimeProvider.System);
        services.AddDbContext<VisionDbContext>(builder => builder.UseNpgsql(connectionString));
        services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        services.AddScoped<IAnalysisRepository, AnalysisRepository>();
        services.AddScoped<IInboxStore, VisionInboxStore>();
        services.AddScoped<IOutboxWriter, OutboxWriter>();

        services.AddSingleton(new ImageStorageOptions(configuration["Vision:Storage:RootPath"] ?? "/data/images"));
        services.AddSingleton<IImageFileReader, LocalImageFileReader>();
        services.AddSingleton<IImageDecodeVerifier, ImageSharpDecodeVerifier>();

        services.AddSingleton(new TesseractOptions(
            configuration["Vision:Ocr:ExecutablePath"] ?? "tesseract",
            configuration["Vision:Ocr:Languages"] ?? "por+eng",
            TimeSpan.FromSeconds(options.StageTimeoutSeconds)));
        services.AddSingleton<ITextRecognizer, TesseractCliRecognizer>();

        services.AddSingleton(new OnnxYoloOptions(
            configuration["Vision:Yolo:ModelPath"] ?? "/app/models/yolov8n.onnx",
            configuration.GetValue("Vision:Yolo:IntraOpNumThreads", 1),
            options.MinConfidence,
            configuration["Vision:Yolo:ModelVersion"]));
        services.AddSingleton<IObjectDetector>(provider =>
            new OnnxYoloDetector(provider.GetRequiredService<OnnxYoloOptions>()));

        services.AddSingleton<VisionMetrics>();
        services.AddSingleton<IAnalysisMetrics>(provider => provider.GetRequiredService<VisionMetrics>());
        services.AddSingleton<ModelLoadState>();
        services.AddSingleton<ImageUploadedMessageProcessor>();

        services.AddHostedService<DatabaseMigrationService>();
        services.AddHostedService<ModelLoadingService>();
        services.AddHostedService<OutboxPublisher>();
        services.AddHostedService<ImageUploadedConsumer>();

        return services;
    }

    public static IHealthChecksBuilder AddVisionHealthChecks(this IHealthChecksBuilder healthChecks)
    {
        ArgumentNullException.ThrowIfNull(healthChecks);

        healthChecks.AddDbContextCheck<VisionDbContext>(tags: [ReadinessTag]);
        healthChecks.AddCheck<PendingMigrationsHealthCheck>("vision-migrations", tags: [ReadinessTag]);
        healthChecks.AddCheck<ModelHealthCheck>("yolo-model", tags: [ReadinessTag]);
        healthChecks.AddCheck<BrokerHealthCheck>("rabbitmq", tags: [ReadinessTag], timeout: BrokerCheckTimeout);
        return healthChecks;
    }
}
