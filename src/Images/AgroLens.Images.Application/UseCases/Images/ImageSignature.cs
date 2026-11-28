namespace AgroLens.Images.Application.UseCases.Images;

public sealed record ImageFormat(string ContentType, string Extension);

public static class ImageSignature
{
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF];
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private static readonly ImageFormat JpegFormat = new("image/jpeg", "jpg");
    private static readonly ImageFormat PngFormat = new("image/png", "png");

    /// <summary>Detects the format from magic bytes and restores the stream position.</summary>
    public static ImageFormat? Detect(Stream content)
    {
        var start = content.Position;
        Span<byte> header = stackalloc byte[8];
        var read = content.ReadAtLeast(header, header.Length, throwOnEndOfStream: false);
        content.Position = start;

        var bytes = header[..read];
        if (bytes.StartsWith(Png))
        {
            return PngFormat;
        }

        return bytes.StartsWith(Jpeg) ? JpegFormat : null;
    }
}
