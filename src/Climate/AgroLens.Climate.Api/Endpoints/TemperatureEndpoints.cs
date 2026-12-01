using AgroLens.BuildingBlocks.Auth;
using AgroLens.Climate.Application.Abstractions.Messaging;
using AgroLens.Climate.Application.UseCases.Temperatures;
using AgroLens.Climate.Domain.Common;
using FluentValidation;

namespace AgroLens.Climate.Api.Endpoints;

public static class TemperatureEndpoints
{
    public static IEndpointRouteBuilder MapTemperatureEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/v1/temperatures", GetTemperaturesAsync)
            .RequireAuthorization(Policies.ClimateRead);
        return app;
    }

    private static async Task<IResult> GetTemperaturesAsync(
        DateTimeOffset? from,
        DateTimeOffset? to,
        IValidator<GetTemperaturesQuery> validator,
        IQueryHandler<GetTemperaturesQuery, TemperaturesResponse> handler,
        CancellationToken ct)
    {
        var query = new GetTemperaturesQuery(from, to);

        var validation = await validator.ValidateAsync(query, ct);
        if (!validation.IsValid)
        {
            return Results.ValidationProblem(
                validation.ToDictionary(),
                title: "Invalid temperature query");
        }

        var result = await handler.HandleAsync(query, ct);
        if (result.IsSuccess)
        {
            return Results.Ok(result.Value);
        }

        return MapError(result.Error);
    }

    private static IResult MapError(Error error)
    {
        if (error.Code == Error.SourceUnavailable.Code)
        {
            return Results.Problem(
                title: "Temperature source unavailable",
                detail: error.Message,
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        return Results.Problem(
            title: "Invalid temperature query",
            detail: error.Message,
            statusCode: StatusCodes.Status400BadRequest);
    }
}
