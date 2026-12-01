using AgroLens.Images.Application.Abstractions;
using AgroLens.Images.Application.Abstractions.Messaging;
using AgroLens.Images.Application.UseCases.DTOs;
using AgroLens.Images.Domain.Common;

namespace AgroLens.Images.Application.UseCases.Images;

public sealed record GetImageByIdQuery(Guid Id) : IQuery<ImageDto>;

public sealed class GetImageByIdHandler(IImageRepository images)
    : IQueryHandler<GetImageByIdQuery, ImageDto>
{
    public async Task<Result<ImageDto>> HandleAsync(GetImageByIdQuery query, CancellationToken ct = default)
    {
        var image = await images.GetByIdAsync(query.Id, ct);
        return image is null
            ? Error.NotFound("Image", query.Id.ToString())
            : ImageDto.From(image);
    }
}
