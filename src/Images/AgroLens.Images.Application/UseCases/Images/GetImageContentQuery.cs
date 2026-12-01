using AgroLens.Images.Application.Abstractions;
using AgroLens.Images.Application.Abstractions.Messaging;
using AgroLens.Images.Domain.Common;

namespace AgroLens.Images.Application.UseCases.Images;

public sealed record GetImageContentQuery(Guid Id) : IQuery<ImageContent>;

public sealed record ImageContent(Stream Content, string ContentType);

public sealed class GetImageContentHandler(IImageRepository images, IImageStorage storage)
    : IQueryHandler<GetImageContentQuery, ImageContent>
{
    public async Task<Result<ImageContent>> HandleAsync(GetImageContentQuery query, CancellationToken ct = default)
    {
        var image = await images.GetByIdAsync(query.Id, ct);
        if (image is null)
        {
            return Error.NotFound("Image", query.Id.ToString());
        }

        var stream = await storage.OpenReadAsync(image.StorageKey, ct);
        return stream is null
            ? Error.NotFound("Image content", query.Id.ToString())
            : new ImageContent(stream, image.ContentType);
    }
}
