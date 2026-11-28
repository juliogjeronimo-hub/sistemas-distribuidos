using AgroLens.Images.Application.Abstractions;
using AgroLens.Images.Domain.Images;
using Microsoft.EntityFrameworkCore;

namespace AgroLens.Images.Infrastructure.Data;

internal sealed class ImageRepository(ImagesDbContext context) : IImageRepository
{
    public async Task AddAsync(Image image, CancellationToken ct)
    {
        await context.Images.AddAsync(image, ct);
    }

    public Task<Image?> GetByIdAsync(Guid id, CancellationToken ct) =>
        context.Images.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);

    public async Task<ImagePage> ListByCapturedAtAsync(
        DateTimeOffset capturedFrom,
        DateTimeOffset capturedTo,
        int page,
        int pageSize,
        CancellationToken ct)
    {
        // Npgsql only writes DateTimeOffset parameters with offset zero to timestamptz.
        var fromUtc = capturedFrom.ToUniversalTime();
        var toUtc = capturedTo.ToUniversalTime();

        var query = context.Images
            .AsNoTracking()
            .Where(x => x.CapturedAt >= fromUtc && x.CapturedAt <= toUtc);

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(x => x.CapturedAt)
            .ThenBy(x => x.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return new ImagePage(items, total);
    }
}
