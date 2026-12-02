using AgroLens.Vision.Domain.Common;

namespace AgroLens.Vision.Application.Ports;

public interface IImageDecodeVerifier
{
    Task<Result> VerifyAsync(Stream imageContent, CancellationToken cancellationToken);
}
