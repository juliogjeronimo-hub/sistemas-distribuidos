using AgroLens.Images.Application.Abstractions;
using AgroLens.Images.Domain.Common;
using AgroLens.Images.Domain.Images;

namespace AgroLens.Images.Application.UseCases.Images;

public sealed record ResolvedCapturedAt(DateTimeOffset Value, CapturedAtSource Source);

public sealed class CapturedAtResolver(IExifReader exif, ImageUploadSettings settings)
{
    public Result<ResolvedCapturedAt> Resolve(DateTimeOffset? clientValue, Stream content)
    {
        if (clientValue is { } client)
        {
            return new ResolvedCapturedAt(client, CapturedAtSource.Client);
        }

        var exifValue = exif.ReadCapturedAt(content);
        content.Position = 0;
        if (exifValue is null)
        {
            return Error.Validation(
                "CapturedAt",
                "CapturedAt was not provided and the image has no EXIF DateTimeOriginal.");
        }

        var zone = TimeZoneInfo.FindSystemTimeZoneById(settings.DefaultTimeZone);
        var wallClock = DateTime.SpecifyKind(exifValue.Value, DateTimeKind.Unspecified);
        var offset = zone.GetUtcOffset(wallClock);
        return new ResolvedCapturedAt(new DateTimeOffset(wallClock, offset), CapturedAtSource.Exif);
    }
}
