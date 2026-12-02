using AgroLens.Vision.Application.Abstractions;
using AgroLens.Vision.Domain.Common;
using Microsoft.Extensions.Logging;

namespace AgroLens.Vision.Application.Decorators;

internal sealed partial class LoggingCommandHandlerDecorator<TCommand, TResponse>(
    ICommandHandler<TCommand, TResponse> inner,
    ILogger<LoggingCommandHandlerDecorator<TCommand, TResponse>> logger)
    : ICommandHandler<TCommand, TResponse>
    where TCommand : ICommand<TResponse>
{
    public async Task<Result<TResponse>> HandleAsync(TCommand command, CancellationToken ct = default)
    {
        var commandName = typeof(TCommand).Name;
        LogStarted(logger, commandName);

        var result = await inner.HandleAsync(command, ct);

        if (result.IsSuccess)
        {
            LogSucceeded(logger, commandName);
        }
        else
        {
            LogFailed(logger, commandName, result.Error.Code, result.Error.Message);
        }

        return result;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Executing command {CommandName}")]
    private static partial void LogStarted(ILogger logger, string commandName);

    [LoggerMessage(Level = LogLevel.Information, Message = "Command {CommandName} succeeded")]
    private static partial void LogSucceeded(ILogger logger, string commandName);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Command {CommandName} failed with error {ErrorCode}: {ErrorMessage}")]
    private static partial void LogFailed(ILogger logger, string commandName, string errorCode, string errorMessage);
}
