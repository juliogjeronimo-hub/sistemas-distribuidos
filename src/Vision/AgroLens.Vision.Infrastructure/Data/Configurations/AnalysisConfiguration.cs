using AgroLens.Vision.Domain.Analyses;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgroLens.Vision.Infrastructure.Data.Configurations;

internal sealed class AnalysisConfiguration : IEntityTypeConfiguration<Analysis>
{
    public const string ImageIdUniqueIndexName = "ux_analyses_image_id";

    public void Configure(EntityTypeBuilder<Analysis> builder)
    {
        builder.ToTable("analyses");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.ImageId).HasColumnName("image_id").IsRequired();
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.ModelName).HasColumnName("model_name").HasMaxLength(200);
        builder.Property(x => x.ModelVersion).HasColumnName("model_version").HasMaxLength(100);
        builder.Property(x => x.DetectDurationMs).HasColumnName("detect_ms");
        builder.Property(x => x.FailureStage).HasColumnName("failure_stage").HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.FailureReason).HasColumnName("failure_reason");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");

        builder.OwnsOne(x => x.Ocr, ocr =>
        {
            ocr.Property(x => x.Text).HasColumnName("ocr_text");
            ocr.Property(x => x.Languages).HasColumnName("ocr_languages").HasMaxLength(64);
            ocr.Property(x => x.DurationMs).HasColumnName("ocr_ms");
        });

        builder.HasMany(x => x.Detections)
            .WithOne()
            .HasForeignKey("analysis_id")
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.ImageId).IsUnique().HasDatabaseName(ImageIdUniqueIndexName);
    }
}
