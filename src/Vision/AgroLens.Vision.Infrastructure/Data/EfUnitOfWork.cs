using AgroLens.Vision.Application;
using AgroLens.Vision.Application.Ports;
using AgroLens.Vision.Domain.Common;
using AgroLens.Vision.Infrastructure.Data.Configurations;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AgroLens.Vision.Infrastructure.Data;

internal sealed class EfUnitOfWork(VisionDbContext context) : IUnitOfWork
{
    public async Task<Result> CommitAsync(CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (DbUpdateException ex) when (IsImageAlreadyAnalyzed(ex))
        {
            return Result.Failure(AnalysisErrors.ImageAlreadyAnalyzed());
        }
    }

    private static bool IsImageAlreadyAnalyzed(DbUpdateException exception) =>
        exception.InnerException is PostgresException postgres
        && postgres.SqlState == PostgresErrorCodes.UniqueViolation
        && postgres.ConstraintName == AnalysisConfiguration.ImageIdUniqueIndexName;
}
