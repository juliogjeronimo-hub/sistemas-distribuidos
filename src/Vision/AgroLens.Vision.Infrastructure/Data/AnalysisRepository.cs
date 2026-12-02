using AgroLens.Vision.Application.Ports;
using AgroLens.Vision.Domain.Analyses;
using Microsoft.EntityFrameworkCore;

namespace AgroLens.Vision.Infrastructure.Data;

internal sealed class AnalysisRepository(VisionDbContext context) : IAnalysisRepository
{
    public Task<bool> ExistsForImageAsync(Guid imageId, CancellationToken cancellationToken) =>
        context.Analyses.AnyAsync(analysis => analysis.ImageId == imageId, cancellationToken);

    public async Task AddAsync(Analysis analysis, CancellationToken cancellationToken)
    {
        await context.Analyses.AddAsync(analysis, cancellationToken);
    }
}
