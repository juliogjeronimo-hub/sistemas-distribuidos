using AgroLens.Climate.Application.Abstractions.Messaging;
using AgroLens.Climate.Application.UseCases.Temperatures;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AgroLens.Climate.Application.DependencyInjection;

public static class ApplicationServiceCollectionExtensions
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton(new ClimateSettings());
        services.AddScoped<IQueryHandler<GetTemperaturesQuery, TemperaturesResponse>, GetTemperaturesHandler>();
        services.AddScoped<IValidator<GetTemperaturesQuery>, GetTemperaturesValidator>();
        return services;
    }
}
