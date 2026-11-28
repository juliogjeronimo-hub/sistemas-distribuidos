using AgroLens.Images.Domain.Images;
using AgroLens.Images.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;

namespace AgroLens.Images.Infrastructure.Data;

public sealed class ImagesDbContext : DbContext
{
    public ImagesDbContext(DbContextOptions<ImagesDbContext> options) : base(options)
    {
    }

    public DbSet<Image> Images => Set<Image>();

    internal DbSet<OutboxMessageEntity> OutboxMessages => Set<OutboxMessageEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ImagesDbContext).Assembly);
    }
}
