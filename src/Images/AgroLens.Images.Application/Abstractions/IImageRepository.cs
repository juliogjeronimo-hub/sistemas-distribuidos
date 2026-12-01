using AgroLens.Images.Domain.Images;

namespace AgroLens.Images.Application.Abstractions;

public sealed record ImagePage(IReadOnlyList<Image> Items, int TotalCount);

public interface IImageRepository
{
    Task AddAsync(Image image, CancellationToken ct);

    Task<Image?> GetByIdAsync(Guid id, CancellationToken ct);

    Task<ImagePage> ListByCapturedAtAsync(
        DateTimeOffset capturedFrom,
        DateTimeOffset capturedTo,
        int page,
        int pageSize,
        CancellationToken ct);
}
