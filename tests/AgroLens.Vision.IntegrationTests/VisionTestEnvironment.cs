using AgroLens.BuildingBlocks.Messaging;
using AgroLens.BuildingBlocks.Messaging.RabbitMq;
using AgroLens.Vision.Application;
using AgroLens.Vision.Application.Abstractions;
using AgroLens.Vision.Application.DependencyInjection;
using AgroLens.Vision.Application.Ports;
using AgroLens.Vision.Application.UseCases;
using AgroLens.Vision.Domain.Common;
using AgroLens.Vision.Infrastructure.Data;
using AgroLens.Vision.Infrastructure.Detection;
using AgroLens.Vision.Infrastructure.Inbox;
using AgroLens.Vision.Infrastructure.Messaging;
using AgroLens.Vision.Infrastructure.Observability;
using AgroLens.Vision.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using AgroLens.BuildingBlocks.Messaging.Inbox;
using AgroLens.BuildingBlocks.Messaging.Outbox;

namespace AgroLens.Vision.IntegrationTests;

internal sealed class VisionTestEnvironment : IAsyncDisposable
{
    private VisionTestEnvironment(ServiceProvider provider, ScriptedEngine engine, FaultSwitch faults, RabbitMqOptions? rabbit)
    {
        Provider = provider;
        Engine = engine;
        Faults = faults;
        Rabbit = rabbit;
    }

    public ServiceProvider Provider { get; }

    public ScriptedEngine Engine { get; }

    public FaultSwitch Faults { get; }

    public RabbitMqOptions? Rabbit { get; }

    public ImageUploadedMessageProcessor Processor => Provider.GetRequiredService<ImageUploadedMessageProcessor>();

    public static async Task<VisionTestEnvironment> CreateAsync(
        VisionContainersFixture containers,
        bool migrate = true,
        bool withBroker = false)
    {
        var connectionString = await containers.CreateDatabaseAsync();
        var rabbit = withBroker ? await containers.CreateVirtualHostAsync() : null;
        var engine = new ScriptedEngine();
        var faults = new FaultSwitch();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddVisionApplication(new VisionOptions());
        services.AddDbContext<VisionDbContext>(builder => builder.UseNpgsql(connectionString));
        services.AddScoped<EfUnitOfWork>();
        services.AddScoped<IUnitOfWork>(sp =>
            new FaultInjectingUnitOfWork(sp.GetRequiredService<EfUnitOfWork>(), faults));
        services.AddScoped<IAnalysisRepository, AnalysisRepository>();
        services.AddScoped<IInboxStore, VisionInboxStore>();
        services.AddScoped<IOutboxWriter, OutboxWriter>();
        services.AddSingleton<IImageFileReader>(engine);
        services.AddSingleton<IImageDecodeVerifier>(engine);
        services.AddSingleton<IObjectDetector>(engine);
        services.AddSingleton<ITextRecognizer>(engine);
        services.AddSingleton<IAnalysisMetrics, NoOpMetrics>();
        services.AddSingleton<ImageUploadedMessageProcessor>();

        if (rabbit is not null)
        {
            services.AddSingleton<IOptions<RabbitMqOptions>>(Options.Create(rabbit));
            services.AddSingleton<RabbitMqConnection>();
            services.AddSingleton<RabbitMqEventBus>();
            services.AddSingleton<IEventBus>(sp => sp.GetRequiredService<RabbitMqEventBus>());
            services.AddSingleton<VisionMetrics>();
            services.AddSingleton<ModelLoadState>();
        }

        var environment = new VisionTestEnvironment(services.BuildServiceProvider(), engine, faults, rabbit);
        if (migrate)
        {
            await environment.WithContextAsync(async context =>
            {
                await context.Database.MigrateAsync();
                return 0;
            });
        }

        return environment;
    }

    public Task<MessageDisposition> ProcessDeliveryAsync(ReadOnlyMemory<byte> body, IReadOnlyBasicProperties properties) =>
        Processor.ProcessAsync(body, properties, CancellationToken.None);

    public static ProcessImageUploadedCommand Command(Guid? messageId = null, Guid? imageId = null, int attempt = 0) =>
        new(
            messageId ?? Guid.CreateVersion7(),
            imageId ?? Guid.CreateVersion7(),
            "images/photo.jpg",
            "correlation-1",
            attempt);

    public async Task<Result<AnalysisOutcome>> ProcessAsync(ProcessImageUploadedCommand command)
    {
        await using var scope = Provider.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<ProcessImageUploadedCommand, AnalysisOutcome>>();
        return await handler.HandleAsync(command);
    }

    public async Task<T> WithContextAsync<T>(Func<VisionDbContext, Task<T>> action)
    {
        await using var scope = Provider.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<VisionDbContext>());
    }

    public Task<int> CountAnalysesAsync(Guid? imageId = null) =>
        WithContextAsync(context => context.Analyses.CountAsync(a => imageId == null || a.ImageId == imageId));

    public Task<int> CountInboxAsync(Guid? messageId = null) =>
        WithContextAsync(context => context.InboxMessages.CountAsync(m => messageId == null || m.MessageId == messageId));

    public Task<int> CountOutboxAsync(string? type = null) =>
        WithContextAsync(context => context.OutboxMessages.CountAsync(m => type == null || m.Type == type));

    public Task<int> CountUnpublishedOutboxAsync() =>
        WithContextAsync(context => context.OutboxMessages.CountAsync(m => m.ProcessedAt == null));

    public ImageUploadedConsumer CreateConsumer()
    {
        var state = Provider.GetRequiredService<ModelLoadState>();
        state.MarkLoaded();
        return new ImageUploadedConsumer(
            Provider.GetRequiredService<RabbitMqConnection>(),
            Processor,
            state,
            Provider.GetRequiredService<VisionMetrics>(),
            Provider.GetRequiredService<ILogger<ImageUploadedConsumer>>());
    }

    public OutboxPublisher CreateOutboxPublisher() =>
        new(
            Provider.GetRequiredService<IServiceScopeFactory>(),
            TimeProvider.System,
            Provider.GetRequiredService<VisionMetrics>(),
            Provider.GetRequiredService<ILogger<OutboxPublisher>>());

    public ValueTask DisposeAsync() => Provider.DisposeAsync();
}
