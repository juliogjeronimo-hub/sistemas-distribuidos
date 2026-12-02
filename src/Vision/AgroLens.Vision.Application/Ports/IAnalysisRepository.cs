using AgroLens.Vision.Domain.Analyses;

namespace AgroLens.Vision.Application.Ports;

public interface IAnalysisRepository
{
    Task<bool> ExistsForImageAsync(Guid imageId, CancellationToken cancellationToken);

    Task AddAsync(Analysis analysis, CancellationToken cancellationToken);
}
