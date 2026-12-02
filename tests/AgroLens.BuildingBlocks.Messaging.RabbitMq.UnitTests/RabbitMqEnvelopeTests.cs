using System.Text;
using AgroLens.BuildingBlocks.Contracts;
using AgroLens.BuildingBlocks.Messaging.RabbitMq;
using Xunit;

namespace AgroLens.BuildingBlocks.Messaging.RabbitMq.UnitTests;

public sealed class RabbitMqEnvelopeTests
{
    private static readonly EventEnvelope SampleEnvelope = new()
    {
        MessageId = Guid.Parse("0196f0a4-1111-7c2a-9d3e-000000000001"),
        OccurredAt = new DateTimeOffset(2026, 12, 2, 13, 0, 0, TimeSpan.Zero),
        CorrelationId = "corr-123",
        CausationId = "0196f0a4-0000-7c2a-9d3e-000000000000",
        Type = "ImageAnalyzedV1",
        Version = 1,
        Producer = "vision",
    };

    [Fact]
    public void TryRead_ReturnsSameEnvelope_WhenPropertiesComeFromToBasicProperties()
    {
        var properties = RabbitMqEnvelope.ToBasicProperties(SampleEnvelope);

        var read = RabbitMqEnvelope.TryRead(properties, out var envelope);

        Assert.True(read);
        Assert.Equal(SampleEnvelope, envelope);
    }

    [Fact]
    public void TryRead_CausationIdEncodedAsBytes_ReturnsCausationId()
    {
        var properties = RabbitMqEnvelope.ToBasicProperties(SampleEnvelope);
        properties.Headers![RabbitMqEnvelope.CausationIdHeader] =
            Encoding.UTF8.GetBytes(SampleEnvelope.CausationId!);

        var read = RabbitMqEnvelope.TryRead(properties, out var envelope);

        Assert.True(read);
        Assert.Equal(SampleEnvelope.CausationId, envelope!.CausationId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-guid")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public void TryRead_RejectsMessage_WhenMessageIdIsMissingOrInvalid(string? messageId)
    {
        var properties = RabbitMqEnvelope.ToBasicProperties(SampleEnvelope);
        properties.MessageId = messageId;

        var read = RabbitMqEnvelope.TryRead(properties, out var envelope);

        Assert.False(read);
        Assert.Null(envelope);
    }

    [Fact]
    public void TryRead_RejectsMessage_WhenVersionHeaderIsMissing()
    {
        var properties = RabbitMqEnvelope.ToBasicProperties(SampleEnvelope);
        properties.Headers!.Remove(RabbitMqEnvelope.VersionHeader);

        var read = RabbitMqEnvelope.TryRead(properties, out var envelope);

        Assert.False(read);
        Assert.Null(envelope);
    }
}
