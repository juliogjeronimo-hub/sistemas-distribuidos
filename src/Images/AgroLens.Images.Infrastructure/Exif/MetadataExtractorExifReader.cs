using AgroLens.Images.Application.Abstractions;
using MetadataExtractor;
using MetadataExtractor.Formats.Exif;

namespace AgroLens.Images.Infrastructure.Exif;

internal sealed class MetadataExtractorExifReader : IExifReader
{
    public DateTime? ReadCapturedAt(Stream content)
    {
        var start = content.CanSeek ? content.Position : 0;
        try
        {
            var directories = ImageMetadataReader.ReadMetadata(content);
            var exif = directories.OfType<ExifSubIfdDirectory>().FirstOrDefault();
            return exif is not null && exif.TryGetDateTime(ExifDirectoryBase.TagDateTimeOriginal, out var value)
                ? value
                : null;
        }
        catch (ImageProcessingException)
        {
            return null;
        }
        catch (IOException)
        {
            return null;
        }
        finally
        {
            if (content.CanSeek)
            {
                content.Position = start;
            }
        }
    }
}
