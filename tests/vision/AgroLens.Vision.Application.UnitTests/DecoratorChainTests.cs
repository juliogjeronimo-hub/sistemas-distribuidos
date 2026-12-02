using System.Reflection;
using AgroLens.Vision.Application.Abstractions;
using AgroLens.Vision.Application.DependencyInjection;
using AgroLens.Vision.Application.Ports;
using AgroLens.Vision.Application.UseCases;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AgroLens.Vision.Application.UnitTests;

public sealed class DecoratorChainTests
{
    [Fact]
    public void AddVisionApplication_AnalyzeImageHandler_IsWrappedByLoggingThenMetrics()
    {
        var services = new ServiceCollection();
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        services.AddSingleton<IImageFileReader>(new FakeFileReader());
        services.AddSingleton<IImageDecodeVerifier>(new FakeDecodeVerifier());
        services.AddSingleton<IObjectDetector>(new FakeDetector());
        services.AddSingleton<ITextRecognizer>(new FakeRecognizer());
        services.AddSingleton<IAnalysisMetrics>(new RecordingMetrics());
        services.AddVisionApplication(new VisionOptions());

        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();
        var outer = scope.ServiceProvider.GetRequiredService<ICommandHandler<AnalyzeImageCommand, AnalysisOutcome>>();

        var chain = new List<string>();
        object? current = outer;
        while (current is not null)
        {
            chain.Add(current.GetType().Name.Split('`')[0]);
            current = InnerHandlerOf(current);
        }

        Assert.Equal(
            ["LoggingCommandHandlerDecorator", "AnalyzeImageMetricsDecorator", nameof(AnalyzeImageHandler)],
            chain);
    }

    private static object? InnerHandlerOf(object handler) =>
        handler.GetType()
            .GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .Where(field => field.FieldType.IsGenericType
                && field.FieldType.GetGenericTypeDefinition() == typeof(ICommandHandler<,>))
            .Select(field => field.GetValue(handler))
            .FirstOrDefault();
}
