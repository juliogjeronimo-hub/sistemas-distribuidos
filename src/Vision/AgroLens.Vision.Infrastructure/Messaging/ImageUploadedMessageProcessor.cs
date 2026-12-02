using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using AgroLens.BuildingBlocks.Contracts;
using AgroLens.BuildingBlocks.Messaging.RabbitMq;
using AgroLens.Vision.Application;
using AgroLens.Vision.Application.Abstractions;
using AgroLens.Vision.Application.UseCases;
using AgroLens.Vision.Domain.Analyses;
using AgroLens.Vision.Domain.Common;
using AgroLens.Vision.Infrastructure.Observability;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;

namespace AgroLens.Vision.Infrastructure.Messaging;

internal sealed partial class ImageUploadedMessageProcessor(
    IServiceScopeFactory scopeFactory,
    VisionOptions options,
    ILogger<ImageUploadedMessageProcessor> logger)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<MessageDisposition> ProcessAsync(
        ReadOnlyMemory<byte> body,
        IReadOnlyBasicProperties properties,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(properties);

        var attempt = ReadRetryCount(properties);
        if (!TryBuildCommand(body.Span, properties, attempt, out var command))
        {
            LogMalformed(logger, properties.MessageId);
            return MessageDisposition.DeadLetter;
        }

        using var logScope = logger.BeginScope(new Dictionary<string, object>
        {
            ["Service"] = VisionTelemetry.ServiceName,
            ["Version"] = VisionTelemetry.ServiceVersion,
            ["CorrelationId"] = command.CorrelationId,
            ["MessageId"] = command.MessageId,
            ["ImageId"] = command.ImageId,
            ["Attempt"] = attempt,
        });

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<ProcessImageUploadedCommand, AnalysisOutcome>>();
            var result = await handler.HandleAsync(command, cancellationToken);
            return ToDisposition(result, attempt);
        }
#pragma warning disable CA1031 // Any infrastructure failure (database, broker) is transient and goes through the retry policy.
        catch (Exception ex) when (ex is not OperationCanceledException)
#pragma warning restore CA1031
        {
            if (attempt < options.MaxRetries)
            {
                LogInfrastructureFailure(logger, ex);
                return MessageDisposition.Retry(attempt + 1);
            }

            LogInfrastructureExhausted(logger, ex, command.MessageId, command.CorrelationId, attempt + 1);
            return MessageDisposition.DeadLetter;
        }
    }

    private MessageDisposition ToDisposition(Result<AnalysisOutcome> result, int attempt)
    {
        if (result.IsFailure)
        {
            LogRejected(logger, result.Error.Code, result.Error.Message);
            return MessageDisposition.DeadLetter;
        }

        var outcome = result.Value;
        LogOutcome(logger, outcome.Kind, outcome.AnalysisId, outcome.Stage, outcome.Reason);

        return outcome.Kind switch
        {
            AnalysisOutcomeKind.Completed
                or AnalysisOutcomeKind.Failed
                or AnalysisOutcomeKind.AlreadyProcessed
                or AnalysisOutcomeKind.ImageAlreadyAnalyzed =>
                MessageDisposition.Ack,
            AnalysisOutcomeKind.RetryRequested => MessageDisposition.Retry(attempt + 1),
            AnalysisOutcomeKind.RetriesExhausted => MessageDisposition.DeadLetter,
            _ => throw new UnreachableException($"Unknown outcome kind {outcome.Kind}."),
        };
    }

    private static bool TryBuildCommand(
        ReadOnlySpan<byte> body,
        IReadOnlyBasicProperties properties,
        int attempt,
        [NotNullWhen(true)] out ProcessImageUploadedCommand? command)
    {
        command = null;
        if (!RabbitMqEnvelope.TryRead(properties, out var envelope)
            || envelope.Type != nameof(ImageUploadedV1)
            || envelope.Version != 1)
        {
            return false;
        }

        ImageUploadedV1? uploaded;
        try
        {
            uploaded = JsonSerializer.Deserialize<ImageUploadedV1>(body, JsonOptions);
        }
        catch (JsonException)
        {
            return false;
        }

        if (uploaded is null)
        {
            return false;
        }

        command = new ProcessImageUploadedCommand(
            envelope.MessageId,
            uploaded.ImageId,
            uploaded.StorageKey,
            envelope.CorrelationId,
            attempt);
        return true;
    }

    private static int ReadRetryCount(IReadOnlyBasicProperties properties)
    {
        if (properties.Headers is null
            || !properties.Headers.TryGetValue(ImageUploadedTopology.RetryCountHeader, out var value))
        {
            return 0;
        }

        return value switch
        {
            int count => Math.Max(0, count),
            long count => (int)Math.Clamp(count, 0, int.MaxValue),
            _ => 0,
        };
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Discarding malformed message {MessageId} to the dead-letter queue")]
    private static partial void LogMalformed(ILogger logger, string? messageId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Command rejected with {ErrorCode}: {ErrorMessage}; dead-lettering")]
    private static partial void LogRejected(ILogger logger, string errorCode, string errorMessage);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Infrastructure failure while processing message")]
    private static partial void LogInfrastructureFailure(ILogger logger, Exception exception);

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "Infrastructure failure persisted after {Executions} executions (CorrelationId {CorrelationId}, MessageId {MessageId}); dead-lettering without ImageAnalysisFailedV1, image stays Pending")]
    private static partial void LogInfrastructureExhausted(
        ILogger logger,
        Exception exception,
        Guid messageId,
        string correlationId,
        int executions);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Analysis outcome {Outcome} (analysis {AnalysisId}, stage {Stage}, reason {Reason})")]
    private static partial void LogOutcome(
        ILogger logger,
        AnalysisOutcomeKind outcome,
        Guid? analysisId,
        AnalysisFailureStage? stage,
        string? reason);
}
