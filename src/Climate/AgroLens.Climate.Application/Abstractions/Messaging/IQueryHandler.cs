using AgroLens.Climate.Domain.Common;

namespace AgroLens.Climate.Application.Abstractions.Messaging;

public interface IQueryHandler<TQuery, TResponse>
    where TQuery : IQuery<TResponse>
{
    Task<Result<TResponse>> HandleAsync(TQuery query, CancellationToken ct = default);
}
