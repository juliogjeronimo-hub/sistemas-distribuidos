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
    
    internal DbSet<ImageDetectionEntity> ImageDetections => Set<ImageDetectionEntity>();
    
    internal DbSet<ImageOcrResultEntity> ImageOcrResults => Set<ImageOcrResultEntity>();

    internal DbSet<OutboxMessageEntity> OutboxMessages => Set<OutboxMessageEntity>();
    
    internal DbSet<InboxMessageEntity> InboxMessages => Set<InboxMessageEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ImagesDbContext).Assembly);
    }
}
