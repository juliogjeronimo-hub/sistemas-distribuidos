using AgroLens.Vision.Application;
using AgroLens.Vision.Domain.Common;
using AgroLens.Vision.Infrastructure.Imaging;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Xunit;

namespace AgroLens.Vision.Infrastructure.UnitTests;

public class ImageSharpDecodeVerifierTests
{
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private readonly ImageSharpDecodeVerifier _verifier = new();

    [Fact]
    public async Task VerifyAsync_ValidPng_ReturnsSuccess()
    {
        using var stream = new MemoryStream(await CreatePngAsync());

        var result = await _verifier.VerifyAsync(stream, CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task VerifyAsync_EmptyStream_ReturnsPermanentImageUndecodable()
    {
        using var stream = new MemoryStream();

        var result = await _verifier.VerifyAsync(stream, CancellationToken.None);

        AssertPermanentUndecodable(result);
    }

    [Fact]
    public async Task VerifyAsync_ValidSignatureWithCorruptBody_ReturnsPermanentImageUndecodable()
    {
        byte[] corrupt = [.. PngSignature, .. Enumerable.Repeat((byte)0xAB, 64)];
        using var stream = new MemoryStream(corrupt);

        var result = await _verifier.VerifyAsync(stream, CancellationToken.None);

        AssertPermanentUndecodable(result);
    }

    [Fact]
    public async Task VerifyAsync_TruncatedPng_ReturnsPermanentImageUndecodable()
    {
        var png = await CreatePngAsync();
        using var stream = new MemoryStream(png[..(png.Length / 2)]);

        var result = await _verifier.VerifyAsync(stream, CancellationToken.None);

        AssertPermanentUndecodable(result);
    }

    private static async Task<byte[]> CreatePngAsync()
    {
        using var image = new Image<Rgb24>(16, 16, new Rgb24(10, 200, 10));
        using var buffer = new MemoryStream();
        await image.SaveAsPngAsync(buffer);
        return buffer.ToArray();
    }

    private static void AssertPermanentUndecodable(Result result)
    {
        Assert.True(result.IsFailure);
        Assert.Equal(AnalysisErrors.ImageUndecodableCode, result.Error.Code);
        Assert.True(AnalysisErrors.IsPermanent(result.Error));
    }
}
