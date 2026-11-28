namespace AgroLens.Images.Application.Abstractions;

public interface IExifReader
{
    /// <summary>
    /// Returns EXIF DateTimeOriginal as a wall-clock value (EXIF carries no time zone),
    /// or <c>null</c> when absent or unreadable.
    /// </summary>
    DateTime? ReadCapturedAt(Stream content);
}
