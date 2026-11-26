using Microsoft.EntityFrameworkCore;

namespace AgroLens.Images.Infrastructure.Data;

public sealed class ImagesDbContext : DbContext
{
    public ImagesDbContext(DbContextOptions<ImagesDbContext> options) : base(options)
    {
    }
}
