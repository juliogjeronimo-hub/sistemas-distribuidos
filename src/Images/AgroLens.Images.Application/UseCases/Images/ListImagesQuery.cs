using AgroLens.Images.Application.Abstractions;
using AgroLens.Images.Application.Abstractions.Messaging;
using AgroLens.Images.Application.UseCases.DTOs;
using AgroLens.Images.Domain.Common;

namespace AgroLens.Images.Application.UseCases.Images;

public sealed record ListImagesQuery(int Page, int PageSize) : IQuery<PaginatedResponse<ImageSummaryDto>>;

public sealed class ListImagesHandler(IImageReader images)
    : IQueryHandler<ListImagesQuery, PaginatedResponse<ImageSummaryDto>>
{
    public async Task<Result<PaginatedResponse<ImageSummaryDto>>> HandleAsync(
        ListImagesQuery query,
        CancellationToken ct = default)
    {
        var page = await images.ListAsync(query.Page, query.PageSize, ct);
        return Result.Ok(page);
    }
}
