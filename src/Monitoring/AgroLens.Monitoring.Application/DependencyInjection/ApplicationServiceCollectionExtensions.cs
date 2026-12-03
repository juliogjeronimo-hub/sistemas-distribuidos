using AgroLens.Monitoring.Application.Abstractions.Messaging;
using AgroLens.Monitoring.Application.UseCases.Timelines;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AgroLens.Monitoring.Application.DependencyInjection;

public static class ApplicationServiceCollectionExtensions
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.TryAddSingleton(new MonitoringSettings());
        services.AddScoped<IQueryHandler<GetTimelineQuery, TimelineResponse>, GetTimelineHandler>();
        services.AddScoped<IValidator<GetTimelineQuery>, GetTimelineValidator>();
        return services;
    }
}
