using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using AgroLens.Images.Application.Abstractions.Messaging;
using AgroLens.Images.Application.DependencyInjection;
using AgroLens.Images.Application.UseCases.DTOs;
using AgroLens.Images.Application.UseCases.Images;
using AgroLens.Images.Domain.Common;
using Xunit;

namespace AgroLens.Images.Api.IntegrationTests;

public sealed record PingCommand : ICommand;

public sealed class PingCommandHandler : ICommandHandler<PingCommand>
{
    public Task<Result> HandleAsync(PingCommand command, CancellationToken ct = default) =>
        Task.FromResult(Result.Success());
}

public sealed class DecoratorChainTests
{
    // The Images service has no command handler until spec 05, so a handler is
    // registered before AddApplicationServices to exercise the real decoration setup.
    [Fact]
    public void AddApplicationServices_WithCommandHandler_WrapsValidationThenLoggingThenHandler()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped<ICommandHandler<PingCommand>, PingCommandHandler>();
        services.AddApplicationServices();

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var outer = scope.ServiceProvider.GetRequiredService<ICommandHandler<PingCommand>>();

        var chain = new List<string>();
        object? current = outer;
        while (current is not null)
        {
            chain.Add(current.GetType().Name.Split('`')[0]);
            current = InnerHandlerOf(current);
        }

        Assert.Equal(
            ["ValidationCommandHandlerDecorator", "LoggingCommandHandlerDecorator", nameof(PingCommandHandler)],
            chain);
    }

    [Fact]
    public void AddApplicationServices_ListImagesHandler_IsRegistered()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplicationServices();

        Assert.Contains(services, d =>
            d.ServiceType == typeof(IQueryHandler<ListImagesQuery, PaginatedResponse<ImageSummaryDto>>)
            && d.ImplementationType == typeof(ListImagesHandler));
    }

    private static object? InnerHandlerOf(object handler) =>
        handler.GetType()
            .GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .Where(f => f.FieldType.IsGenericType
                        && f.FieldType.GetGenericTypeDefinition() == typeof(ICommandHandler<>))
            .Select(f => f.GetValue(handler))
            .FirstOrDefault();
}
