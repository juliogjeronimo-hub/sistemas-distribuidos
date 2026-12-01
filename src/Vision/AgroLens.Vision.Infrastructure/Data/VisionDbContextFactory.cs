using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace AgroLens.Vision.Infrastructure.Data;

public sealed class VisionDbContextFactory : IDesignTimeDbContextFactory<VisionDbContext>
{
    public VisionDbContext CreateDbContext(string[] args)
    {
        var builder = new DbContextOptionsBuilder<VisionDbContext>();
        builder.UseNpgsql("Host=localhost;Port=5432;Database=agrolens_vision;Username=postgres;Password=postgres");
        return new VisionDbContext(builder.Options);
    }
}
