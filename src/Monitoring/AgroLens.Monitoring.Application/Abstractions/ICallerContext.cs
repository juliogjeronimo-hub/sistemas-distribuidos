namespace AgroLens.Monitoring.Application.Abstractions;

public interface ICallerContext
{
    string? AuthorizationHeader { get; }

    string CorrelationId { get; }
}
