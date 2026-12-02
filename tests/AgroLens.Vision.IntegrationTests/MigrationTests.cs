using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AgroLens.Vision.IntegrationTests;

[Collection(VisionContainersGroup.Name)]
public sealed class MigrationTests(VisionContainersFixture containers)
{
    [Fact]
    public async Task Migrate_CleanDatabase_AppliesInitialVisionAndMatchesModel()
    {
        await using var environment = await VisionTestEnvironment.CreateAsync(containers, migrate: false);

        var result = await environment.WithContextAsync(async context =>
        {
            await context.Database.MigrateAsync();
            return new
            {
                Applied = (await context.Database.GetAppliedMigrationsAsync()).ToList(),
                Pending = (await context.Database.GetPendingMigrationsAsync()).ToList(),
                HasModelChanges = context.Database.HasPendingModelChanges(),
                Tables = await context.Database
                    .SqlQuery<string>($"SELECT table_name AS \"Value\" FROM information_schema.tables WHERE table_schema = 'public'")
                    .ToListAsync(),
            };
        });

        Assert.Single(result.Applied);
        Assert.EndsWith("InitialVision", result.Applied[0], StringComparison.Ordinal);
        Assert.Empty(result.Pending);
        Assert.False(result.HasModelChanges);
        Assert.Contains("analyses", result.Tables);
        Assert.Contains("detections", result.Tables);
        Assert.Contains("inbox_messages", result.Tables);
        Assert.Contains("outbox_messages", result.Tables);
    }

    [Fact]
    public async Task Migrate_CleanDatabase_CreatesOutboxColumnsAndPendingIndex()
    {
        await using var environment = await VisionTestEnvironment.CreateAsync(containers);

        var (columns, pendingIndex) = await environment.WithContextAsync(async context =>
        {
            var outboxColumns = await context.Database
                .SqlQuery<string>($"SELECT column_name || ':' || data_type AS \"Value\" FROM information_schema.columns WHERE table_name = 'outbox_messages'")
                .ToListAsync();
            var index = await context.Database
                .SqlQuery<string>($"SELECT indexdef AS \"Value\" FROM pg_indexes WHERE indexname = 'ix_outbox_messages_pending'")
                .SingleAsync();
            return (outboxColumns, index);
        });

        Assert.Contains("id:uuid", columns);
        Assert.Contains("type:character varying", columns);
        Assert.Contains("payload:jsonb", columns);
        Assert.Contains("headers:jsonb", columns);
        Assert.Contains("occurred_at:timestamp with time zone", columns);
        Assert.Contains("processed_at:timestamp with time zone", columns);
        Assert.Contains("attempts:integer", columns);
        Assert.Contains("last_error:text", columns);
        Assert.Contains("processed_at IS NULL", pendingIndex, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Migrate_CleanDatabase_CreatesUniqueImageIndexAndInboxCompositeKey()
    {
        await using var environment = await VisionTestEnvironment.CreateAsync(containers);

        var (imageIndex, inboxKey) = await environment.WithContextAsync(async context =>
        {
            var image = await context.Database
                .SqlQuery<string>($"SELECT indexdef AS \"Value\" FROM pg_indexes WHERE indexname = 'ux_analyses_image_id'")
                .SingleAsync();
            var key = await context.Database
                .SqlQuery<string>($"SELECT indexdef AS \"Value\" FROM pg_indexes WHERE indexname = 'PK_inbox_messages'")
                .SingleAsync();
            return (image, key);
        });

        Assert.Contains("UNIQUE", imageIndex, StringComparison.Ordinal);
        Assert.Contains("(image_id)", imageIndex, StringComparison.Ordinal);
        Assert.Contains("(message_id, consumer)", inboxKey, StringComparison.Ordinal);
    }
}
