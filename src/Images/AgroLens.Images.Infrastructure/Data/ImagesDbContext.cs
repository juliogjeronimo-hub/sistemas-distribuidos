using Microsoft.EntityFrameworkCore;
using AgroLens.Images.Domain.Aggregates;
using AgroLens.Images.Infrastructure.Data.Configurations;

namespace AgroLens.Images.Infrastructure.Data;

public sealed class ImagesDbContext : DbContext
{
    public ImagesDbContext(DbContextOptions<ImagesDbContext> options) : base(options)
    {
    }

    public DbSet<Product> Products => Set<Product>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfiguration(new ProductEntityTypeConfiguration());
    }
}
