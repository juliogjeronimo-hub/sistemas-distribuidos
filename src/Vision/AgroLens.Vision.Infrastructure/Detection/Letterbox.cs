namespace AgroLens.Vision.Infrastructure.Detection;

public readonly record struct Letterbox(
    int OriginalWidth,
    int OriginalHeight,
    int InputSize,
    double Scale,
    int ScaledWidth,
    int ScaledHeight,
    int PadX,
    int PadY)
{
    public static Letterbox Create(int width, int height, int inputSize)
    {
        var scale = Math.Min((double)inputSize / width, (double)inputSize / height);
        var scaledWidth = Math.Max(1, (int)Math.Round(width * scale));
        var scaledHeight = Math.Max(1, (int)Math.Round(height * scale));
        return new Letterbox(
            width,
            height,
            inputSize,
            scale,
            scaledWidth,
            scaledHeight,
            (inputSize - scaledWidth) / 2,
            (inputSize - scaledHeight) / 2);
    }
}
