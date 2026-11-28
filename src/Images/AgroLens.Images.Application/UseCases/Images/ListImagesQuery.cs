using AgroLens.Images.Application.Abstractions;
using AgroLens.Images.Application.Abstractions.Messaging;
using AgroLens.Images.Application.UseCases.DTOs;
using AgroLens.Images.Domain.Common;

namespace AgroLens.Images.Application.UseCases.Images;

public sealed record ListImagesQuery(DateTimeOffset From, DateTimeOffset To, int Page, int PageSize)
    : IQuery<PaginatedResponse<ImageDto>>;

public sealed class ListImagesHandler(IImageRepository images)
    : IQueryHandler<ListImagesQuery, PaginatedResponse<ImageDto>>
{
    public static readonly TimeSpan MaxRange = TimeSpan.FromDays(31);

    public async Task<Result<PaginatedResponse<ImageDto>>> HandleAsync(
        ListImagesQuery query,
        CancellationToken ct = default)
    {
        if (query.From > query.To)
        {
            return Error.Validation("From", "'from' must not be after 'to'.");
        }

        if (query.To - query.From > MaxRange)
        {
            return Error.Validation("To", "The interval cannot exceed 31 days.");
        }

        var page = await images.ListByCapturedAtAsync(query.From, query.To, query.Page, query.PageSize, ct);
        var items = page.Items.Select(ImageDto.From).ToList();
        return Result.Ok(new PaginatedResponse<ImageDto>(items, query.Page, query.PageSize, page.TotalCount));
    }
}
