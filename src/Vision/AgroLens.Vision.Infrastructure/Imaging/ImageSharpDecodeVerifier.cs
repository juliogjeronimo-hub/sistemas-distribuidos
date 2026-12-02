using AgroLens.Vision.Application;
using AgroLens.Vision.Application.Ports;
using AgroLens.Vision.Domain.Common;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace AgroLens.Vision.Infrastructure.Imaging;

public sealed class ImageSharpDecodeVerifier : IImageDecodeVerifier
{
    public async Task<Result> VerifyAsync(Stream imageContent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(imageContent);

        try
        {
            using var image = await Image.LoadAsync<Rgb24>(imageContent, cancellationToken);
            return Result.Success();
        }
        catch (ImageFormatException ex)
        {
            return Result.Failure(AnalysisErrors.ImageUndecodable(ex.Message));
        }
    }
}
