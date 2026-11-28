using AgroLens.BuildingBlocks.Auth;
using AgroLens.Images.Application.Abstractions.Messaging;
using AgroLens.Images.Application.UseCases.DTOs;
using AgroLens.Images.Application.UseCases.Images;

namespace AgroLens.Images.Api.Endpoints;

internal static class ImageEndpoints
{
    private const int MaxPageSize = 100;

    public static IEndpointRouteBuilder MapImageEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/v1/images", ListImagesAsync)
            .RequireAuthorization(Policies.ImagesRead);

        return app;
    }

    private static async Task<IResult> ListImagesAsync(
        IQueryHandler<ListImagesQuery, PaginatedResponse<ImageDto>> handler,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken ct,
        int page = 1,
        int pageSize = 20)
    {
        var query = new ListImagesQuery(from, to, Math.Max(page, 1), Math.Clamp(pageSize, 1, MaxPageSize));
        var result = await handler.HandleAsync(query, ct);

        if (result.IsSuccess)
        {
            return Results.Ok(result.Value);
        }

        return result.Error.Code.StartsWith("Validation.", StringComparison.Ordinal)
            ? Results.Problem(title: "Invalid request", detail: result.Error.Message, statusCode: 400)
            : Results.Problem(title: "Unexpected error", detail: result.Error.ToString(), statusCode: 500);
    }
}
