using AgroLens.Vision.Infrastructure.Messaging;
using Xunit;

namespace AgroLens.Vision.Infrastructure.UnitTests;

public sealed class ImageUploadedTopologyTests
{
    [Theory]
    [InlineData(0, "vision.image-uploaded.v1.retry.1s")]
    [InlineData(1, "vision.image-uploaded.v1.retry.5s")]
    [InlineData(2, "vision.image-uploaded.v1.retry.25s")]
    public void RetryQueueFor_EachRetryIndex_ReturnsItsBackoffQueue(int retryIndex, string expectedQueue)
    {
        Assert.Equal(expectedQueue, ImageUploadedTopology.RetryQueueFor(retryIndex));
    }

    [Theory]
    [InlineData(-1, "vision.image-uploaded.v1.retry.1s")]
    [InlineData(3, "vision.image-uploaded.v1.retry.25s")]
    public void RetryQueueFor_IndexOutOfRange_ClampsToNearestBackoffQueue(int retryIndex, string expectedQueue)
    {
        Assert.Equal(expectedQueue, ImageUploadedTopology.RetryQueueFor(retryIndex));
    }
}
