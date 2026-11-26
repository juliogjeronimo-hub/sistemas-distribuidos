using Microsoft.EntityFrameworkCore;
using AgroLens.Images.Infrastructure.Data;

namespace AgroLens.Images.Api.Middleware;

public static class MigrationExtensions
{
    public static WebApplication ApplyMigrations(this WebApplication app, IHostEnvironment env)
    {
        if (env.IsDevelopment())
        {
            using var scope = app.Services.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<ImagesDbContext>();
            dbContext.Database.Migrate();
        }

        return app;
    }
}
