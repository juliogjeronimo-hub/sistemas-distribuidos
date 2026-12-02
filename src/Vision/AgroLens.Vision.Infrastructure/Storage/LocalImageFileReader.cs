using AgroLens.Vision.Application;
using AgroLens.Vision.Application.Ports;
using AgroLens.Vision.Domain.Common;

namespace AgroLens.Vision.Infrastructure.Storage;

public sealed record ImageStorageOptions(string RootPath);

public sealed class LocalImageFileReader : IImageFileReader
{
    private const int BufferSize = 81920;

    private readonly string _root;
    private readonly string _rootPrefix;

    public LocalImageFileReader(ImageStorageOptions options)
    {
        _root = Path.GetFullPath(options.RootPath);
        _rootPrefix = _root.EndsWith(Path.DirectorySeparatorChar)
            ? _root
            : _root + Path.DirectorySeparatorChar;
    }

    public Task<Result<Stream>> OpenReadAsync(string storageKey, CancellationToken cancellationToken)
    {
        var path = ResolvePath(storageKey);
        if (path is null)
        {
            return Task.FromResult(Result.Failure<Stream>(AnalysisErrors.ImageNotFound(storageKey)));
        }

        try
        {
            var stream = new FileStream(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                BufferSize,
                useAsync: true);

            if (stream.Length == 0)
            {
                stream.Dispose();
                return Task.FromResult(Result.Failure<Stream>(
                    AnalysisErrors.ImageUnreadable(storageKey, "file is empty")));
            }

            return Task.FromResult(Result.Success<Stream>(stream));
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return Task.FromResult(Result.Failure<Stream>(AnalysisErrors.ImageNotFound(storageKey)));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Task.FromResult(Result.Failure<Stream>(AnalysisErrors.ImageUnreadable(storageKey, ex.Message)));
        }
    }

    private string? ResolvePath(string storageKey)
    {
        try
        {
            var path = Path.GetFullPath(Path.Combine(_root, storageKey));
            return path.StartsWith(_rootPrefix, StringComparison.Ordinal) ? path : null;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}
