using AgroLens.BuildingBlocks.Auth;
using AgroLens.Monitoring.Application.Abstractions.Messaging;
using AgroLens.Monitoring.Application.UseCases.Timelines;
using AgroLens.Monitoring.Domain.Common;
using FluentValidation;

namespace AgroLens.Monitoring.Api.Endpoints;

public static class TimelineEndpoints
{
    public static IEndpointRouteBuilder MapTimelineEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/v1/timeline", GetTimelineAsync)
            .RequireAuthorization(Policies.MonitoringRead);
        return app;
    }

    private static async Task<IResult> GetTimelineAsync(
        DateTimeOffset? from,
        DateTimeOffset? to,
        IValidator<GetTimelineQuery> validator,
        IQueryHandler<GetTimelineQuery, TimelineResponse> handler,
        CancellationToken ct)
    {
        var query = new GetTimelineQuery(from, to);

        var validation = await validator.ValidateAsync(query, ct);
        if (!validation.IsValid)
        {
            return Results.ValidationProblem(
                validation.ToDictionary(),
                title: "Invalid timeline query");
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
        if (error.Code.StartsWith("Validation.", StringComparison.Ordinal))
        {
            return Results.Problem(
                title: "Invalid timeline query",
                detail: error.Message,
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (error.Code == Error.SourceUnauthorized.Code)
        {
            return Results.Problem(
                title: "Data source rejected the token",
                detail: error.Message,
                statusCode: StatusCodes.Status401Unauthorized);
        }

        if (error.Code == Error.SourceForbidden.Code)
        {
            return Results.Problem(
                title: "Data source denied access",
                detail: error.Message,
                statusCode: StatusCodes.Status403Forbidden);
        }

        return Results.Problem(
            title: "Timeline sources unavailable",
            detail: error.Message,
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
}
