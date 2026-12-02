using AgroLens.Vision.Application;
using AgroLens.Vision.Domain.Common;
using AgroLens.Vision.Infrastructure.Storage;
using Xunit;

namespace AgroLens.Vision.Infrastructure.UnitTests;

public sealed class LocalImageFileReaderTests : IDisposable
{
    private readonly string _root;
    private readonly LocalImageFileReader _reader;

    public LocalImageFileReaderTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "vision-reader-" + Guid.CreateVersion7());
        Directory.CreateDirectory(_root);
        _reader = new LocalImageFileReader(new ImageStorageOptions(_root));
    }

    public void Dispose()
    {
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task OpenReadAsync_MissingFile_ReturnsPermanentImageNotFound()
    {
        var result = await _reader.OpenReadAsync("2026/missing.jpg", CancellationToken.None);

        AssertPermanentFailure(result, AnalysisErrors.ImageNotFoundCode);
    }

    [Fact]
    public async Task OpenReadAsync_EmptyFile_ReturnsPermanentImageUnreadable()
    {
        WriteFile("empty.jpg", []);

        var result = await _reader.OpenReadAsync("empty.jpg", CancellationToken.None);

        AssertPermanentFailure(result, AnalysisErrors.ImageUnreadableCode);
    }

    [Fact]
    public async Task OpenReadAsync_FileLockedByAnotherHandle_ReturnsPermanentImageUnreadable()
    {
        var path = WriteFile("locked.jpg", [1, 2, 3]);
        using var exclusive = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        var result = await _reader.OpenReadAsync("locked.jpg", CancellationToken.None);

        AssertPermanentFailure(result, AnalysisErrors.ImageUnreadableCode);
    }

    // Opening a directory raises the same UnauthorizedAccessException as a denied ACL,
    // which is the portable way to exercise the access-denied branch without changing ACLs.
    [Fact]
    public async Task OpenReadAsync_KeyPointsToDirectory_ReturnsPermanentImageUnreadable()
    {
        Directory.CreateDirectory(Path.Combine(_root, "folder.jpg"));

        var result = await _reader.OpenReadAsync("folder.jpg", CancellationToken.None);

        AssertPermanentFailure(result, AnalysisErrors.ImageUnreadableCode);
    }

    [Fact]
    public async Task OpenReadAsync_KeyEscapesStorageRoot_ReturnsImageNotFoundEvenWhenTargetExists()
    {
        var outsideName = "outside-" + Guid.CreateVersion7() + ".jpg";
        var outsidePath = Path.Combine(Path.GetDirectoryName(_root)!, outsideName);
        File.WriteAllBytes(outsidePath, [1, 2, 3]);

        try
        {
            var result = await _reader.OpenReadAsync("../" + outsideName, CancellationToken.None);

            AssertPermanentFailure(result, AnalysisErrors.ImageNotFoundCode);
        }
        finally
        {
            File.Delete(outsidePath);
        }
    }

    [Fact]
    public async Task OpenReadAsync_KeyWithInvalidPathCharacters_ReturnsPermanentImageNotFound()
    {
        var result = await _reader.OpenReadAsync("bad\0name.jpg", CancellationToken.None);

        AssertPermanentFailure(result, AnalysisErrors.ImageNotFoundCode);
    }

    [Fact]
    public async Task OpenReadAsync_ExistingFile_ReturnsStreamPositionedAtStart()
    {
        byte[] content = [10, 20, 30, 40, 50];
        WriteFile("photo.jpg", content);

        var result = await _reader.OpenReadAsync("photo.jpg", CancellationToken.None);

        Assert.True(result.IsSuccess);
        await using var stream = result.Value;
        Assert.Equal(0, stream.Position);
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer);
        Assert.Equal(content, buffer.ToArray());
    }

    private string WriteFile(string key, byte[] content)
    {
        var path = Path.Combine(_root, key);
        File.WriteAllBytes(path, content);
        return path;
    }

    private static void AssertPermanentFailure(Result<Stream> result, string expectedCode)
    {
        Assert.True(result.IsFailure);
        Assert.Equal(expectedCode, result.Error.Code);
        Assert.True(AnalysisErrors.IsPermanent(result.Error));
    }
}
