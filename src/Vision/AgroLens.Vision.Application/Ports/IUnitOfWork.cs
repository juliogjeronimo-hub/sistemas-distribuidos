using AgroLens.Vision.Domain.Common;

namespace AgroLens.Vision.Application.Ports;

public interface IUnitOfWork
{
    Task<Result> CommitAsync(CancellationToken cancellationToken);
}
