using System.Globalization;
using AgroLens.BuildingBlocks.Auth;
using AgroLens.Images.Api.Middleware;
using AgroLens.Images.Application.Abstractions;
using AgroLens.Images.Application.Abstractions.Messaging;
using AgroLens.Images.Application.UseCases.DTOs;
using AgroLens.Images.Application.UseCases.Images;
using AgroLens.Images.Domain.Common;
using Microsoft.AspNetCore.Mvc;

namespace AgroLens.Images.Api.Endpoints;

internal static class ImageEndpoints
{
    private const int MaxPageSize = 100;

    // Room for multipart boundaries and the capturedAt field on top of the file itself.
    private const long MultipartOverheadBytes = 64 * 1024;

    public static IEndpointRouteBuilder MapImageEndpoints(this IEndpointRouteBuilder app)
    {
        var settings = app.ServiceProvider.GetRequiredService<ImageUploadSettings>();

        app.MapPost("/v1/images", UploadAsync)
            .RequireAuthorization(Policies.ImagesWrite)
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(settings.MaxFileSizeBytes + MultipartOverheadBytes))
            .WithFormOptions(multipartBodyLengthLimit: settings.MaxFileSizeBytes);

        app.MapGet("/v1/images", ListImagesAsync)
            .RequireAuthorization(Policies.ImagesRead);

        app.MapGet("/v1/images/{id:guid}", GetByIdAsync)
            .RequireAuthorization(Policies.ImagesRead);

        app.MapGet("/v1/images/{id:guid}/content", GetContentAsync)
            .RequireAuthorization(Policies.ImagesRead);

        return app;
    }

    private static async Task<IResult> UploadAsync(
        HttpContext httpContext,
        ICommandHandler<UploadImageCommand, UploadImageResult> handler,
        ICurrentUser currentUser,
        IFormFile? file,
        [FromForm] string? capturedAt,
        CancellationToken ct)
    {
        if (file is null || file.Length == 0)
        {
            return Results.Problem(title: "Invalid request", detail: "Form field 'file' is required.", statusCode: 400);
        }

        DateTimeOffset? parsedCapturedAt = null;
        if (!string.IsNullOrWhiteSpace(capturedAt))
        {
            if (!TryParseWithOffset(capturedAt, out var value))
            {
                return Results.Problem(
                    title: "Invalid request",
                    detail: "'capturedAt' must be an ISO 8601 date-time with offset.",
                    statusCode: 400);
            }

            parsedCapturedAt = value;
        }

        if (currentUser.UserId is not { Length: > 0 } userId)
        {
            return Results.Unauthorized();
        }

        var correlationId = httpContext.Items[CorrelationIdMiddleware.HttpContextItemKey] as string
            ?? Guid.CreateVersion7().ToString();

        await using var content = new MemoryStream(checked((int)file.Length));
        await file.CopyToAsync(content, ct);
        content.Position = 0;

        var command = new UploadImageCommand(content, parsedCapturedAt, userId, correlationId);
        var result = await handler.HandleAsync(command, ct);

        return result.IsSuccess
            ? Results.Accepted($"/v1/images/{result.Value.Id}", new { id = result.Value.Id, status = result.Value.Status })
            : ToProblem(result.Error);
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

        return result.IsSuccess ? Results.Ok(result.Value) : ToProblem(result.Error);
    }

    private static async Task<IResult> GetByIdAsync(
        IQueryHandler<GetImageByIdQuery, ImageDto> handler,
        Guid id,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new GetImageByIdQuery(id), ct);
        return result.IsSuccess ? Results.Ok(result.Value) : ToProblem(result.Error);
    }

    private static async Task<IResult> GetContentAsync(
        HttpContext httpContext,
        IQueryHandler<GetImageContentQuery, ImageContent> handler,
        Guid id,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new GetImageContentQuery(id), ct);
        if (result.IsFailure)
        {
            return ToProblem(result.Error);
        }

        httpContext.Response.Headers.ContentDisposition = "inline";
        httpContext.Response.Headers.XContentTypeOptions = "nosniff";
        return Results.Stream(result.Value.Content, result.Value.ContentType);
    }

    private static bool TryParseWithOffset(string input, out DateTimeOffset value)
    {
        value = default;
        if (!DateTime.TryParse(input, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dateTime)
            || dateTime.Kind == DateTimeKind.Unspecified)
        {
            return false;
        }

        return DateTimeOffset.TryParse(input, CultureInfo.InvariantCulture, DateTimeStyles.None, out value);
    }

    private static IResult ToProblem(Error error)
    {
        if (error.Code == $"Validation.{UploadImageValidator.FileSizeProperty}")
        {
            return Results.Problem(title: "Payload too large", detail: error.Message, statusCode: 413);
        }

        if (error.Code.StartsWith("Validation.", StringComparison.Ordinal))
        {
            return Results.Problem(title: "Invalid request", detail: error.Message, statusCode: 400);
        }

        if (error.Code.EndsWith(".NotFound", StringComparison.Ordinal))
        {
            return Results.Problem(title: "Not found", detail: error.Message, statusCode: 404);
        }

        return Results.Problem(title: "Unexpected error", detail: error.Code, statusCode: 500);
    }
}
