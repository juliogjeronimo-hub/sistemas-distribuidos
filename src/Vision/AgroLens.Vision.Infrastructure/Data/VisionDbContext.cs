using AgroLens.BuildingBlocks.Messaging.Inbox;
using AgroLens.BuildingBlocks.Messaging.Outbox;
using AgroLens.Vision.Domain.Analyses;
using Microsoft.EntityFrameworkCore;

namespace AgroLens.Vision.Infrastructure.Data;

public sealed class VisionDbContext : DbContext
{
    public VisionDbContext(DbContextOptions<VisionDbContext> options) : base(options)
    {
    }

    public DbSet<Analysis> Analyses => Set<Analysis>();

    internal DbSet<InboxMessageEntity> InboxMessages => Set<InboxMessageEntity>();

    internal DbSet<OutboxMessageEntity> OutboxMessages => Set<OutboxMessageEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(VisionDbContext).Assembly);
    }
}
