using AgroLens.Images.Application.Abstractions;

namespace AgroLens.Images.Infrastructure.Data;

internal sealed class UnitOfWork : IUnitOfWork
{
    private readonly ImagesDbContext _context;

    public UnitOfWork(ImagesDbContext context)
    {
        _context = context;
    }

    public async Task CommitAsync(CancellationToken ct)
    {
        await _context.SaveChangesAsync(ct);
    }
}
