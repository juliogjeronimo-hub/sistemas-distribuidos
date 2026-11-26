using Microsoft.EntityFrameworkCore;
using AgroLens.Catalog.Domain.Aggregates;
using AgroLens.Catalog.Infrastructure.Data.Configurations;

namespace AgroLens.Catalog.Infrastructure.Data;

public sealed class CatalogDbContext : DbContext
{
    public CatalogDbContext(DbContextOptions<CatalogDbContext> options) : base(options)
    {
    }

    public DbSet<Product> Products => Set<Product>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfiguration(new ProductEntityTypeConfiguration());
    }
}
