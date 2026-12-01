using AgroLens.Images.Application.Abstractions;
using AgroLens.Images.Domain.Images;
using Microsoft.EntityFrameworkCore;

namespace AgroLens.Images.Infrastructure.Data;

internal sealed class ImageRepository(ImagesDbContext context) : IImageRepository
{
    public async Task AddAsync(Image image, CancellationToken ct)
    {
        await context.Images.AddAsync(image, ct);

        if (image.Detections.Count > 0)
        {
            foreach (var detection in image.Detections)
            {
                context.ImageDetections.Add(new ImageDetectionEntity
                {
                    ImageId = image.Id,
                    ClassName = detection.ClassName,
                    Confidence = detection.Confidence,
                    X = detection.X,
                    Y = detection.Y,
                    Width = detection.Width,
                    Height = detection.Height
                });
            }
        }

        if (image.Ocr != null)
        {
            context.ImageOcrResults.Add(new ImageOcrResultEntity
            {
                ImageId = image.Id,
                Text = image.Ocr.Text,
                Languages = image.Ocr.Languages,
                CreatedAt = image.Ocr.CreatedAt
            });
        }
    }

    public async Task<Image?> GetByIdAsync(Guid id, CancellationToken ct)
    {
        return await context.Images.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
    }

    public async Task<ImagePage> ListByCapturedAtAsync(
        DateTimeOffset capturedFrom,
        DateTimeOffset capturedTo,
        int page,
        int pageSize,
        CancellationToken ct)
    {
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

