using AgroLens.Images.Application.Abstractions;

namespace AgroLens.Images.Infrastructure.Storage;

internal sealed class LocalFileImageStorage(LocalStorageOptions options) : IImageStorage
{
    private readonly string _root = Path.GetFullPath(options.RootPath);

    public async Task SaveAsync(string storageKey, Stream content, CancellationToken ct)
    {
        var target = ResolvePath(storageKey);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);

        var temporary = $"{target}.{Guid.NewGuid():N}.tmp";
        try
        {
            await using (var file = new FileStream(
                temporary,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 81920,
                useAsync: true))
            {
                await content.CopyToAsync(file, ct);
                await file.FlushAsync(ct);
            }

            File.Move(temporary, target, overwrite: false);
        }
        catch
        {
            File.Delete(temporary);
            throw;
        }
    }

    public Task<Stream?> OpenReadAsync(string storageKey, CancellationToken ct)
    {
        var path = ResolvePath(storageKey);
        if (!File.Exists(path))
        {
            return Task.FromResult<Stream?>(null);
        }

        Stream stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 81920,
            useAsync: true);
        return Task.FromResult<Stream?>(stream);
    }

    public Task DeleteAsync(string storageKey, CancellationToken ct)
    {
        File.Delete(ResolvePath(storageKey));
        return Task.CompletedTask;
    }

    private string ResolvePath(string storageKey)
    {
        var path = Path.GetFullPath(Path.Combine(_root, storageKey));
        if (!path.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new ArgumentException("Storage key resolves outside the storage root.", nameof(storageKey));
        }

        return path;
    }
}

internal sealed record LocalStorageOptions(string RootPath);
