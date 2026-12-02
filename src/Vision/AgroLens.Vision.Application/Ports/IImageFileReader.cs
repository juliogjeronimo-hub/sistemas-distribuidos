using AgroLens.Vision.Domain.Common;

namespace AgroLens.Vision.Application.Ports;

public interface IImageFileReader
{
    Task<Result<Stream>> OpenReadAsync(string storageKey, CancellationToken cancellationToken);
}
