using AgroLens.Vision.Application.Abstractions;
using AgroLens.Vision.Application.Decorators;
using AgroLens.Vision.Application.Pipeline;
using AgroLens.Vision.Application.Ports;
using AgroLens.Vision.Application.UseCases;
using AgroLens.Vision.Domain.Analyses;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AgroLens.Vision.Application.DependencyInjection;

public static class ApplicationServiceCollectionExtensions
{
    public static IServiceCollection AddVisionApplication(this IServiceCollection services, VisionOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var validation = options.Validate();
        if (validation.IsFailure)
        {
            throw new InvalidOperationException($"Invalid Vision settings: {validation.Error.Message}");
        }

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton(options);
        services.AddSingleton(DetectionPolicy.Create(options.Classes, options.MinConfidence).Value);
        services.AddSingleton<StageRunner>();
        services.AddSingleton<IImageAnalysisPipeline, ImageAnalysisPipeline>();
        services.AddScoped<IAnalysisResultRecorder, AnalysisResultRecorder>();

        services.Scan(scan => scan
            .FromAssemblies(typeof(ApplicationServiceCollectionExtensions).Assembly)
            .AddClasses(
                classes => classes.InExactNamespaceOf<AnalyzeImageHandler>().AssignableTo(typeof(ICommandHandler<,>)),
                publicOnly: false)
                .AsImplementedInterfaces()
                .WithScopedLifetime());

        // Scrutor wraps in reverse registration order: Logging -> Metrics -> Handler.
        services.TryDecorate<ICommandHandler<AnalyzeImageCommand, AnalysisOutcome>, AnalyzeImageMetricsDecorator>();
        services.TryDecorate(typeof(ICommandHandler<,>), typeof(LoggingCommandHandlerDecorator<,>));

        return services;
    }
}
