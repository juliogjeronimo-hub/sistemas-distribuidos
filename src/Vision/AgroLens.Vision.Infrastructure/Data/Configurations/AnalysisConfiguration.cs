using AgroLens.Vision.Domain.Analyses;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgroLens.Vision.Infrastructure.Data.Configurations;

internal sealed class AnalysisConfiguration : IEntityTypeConfiguration<Analysis>
{
    public void Configure(EntityTypeBuilder<Analysis> builder)
    {
        builder.ToTable("analyses");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.ImageId).HasColumnName("image_id").IsRequired();
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().IsRequired();
        builder.Property(x => x.ModelName).HasColumnName("model_name");
        builder.Property(x => x.ModelVersion).HasColumnName("model_version");
        builder.Property(x => x.DetectDurationMs).HasColumnName("detect_duration_ms");
        builder.Property(x => x.FailureStage).HasColumnName("failure_stage").HasConversion<string?>();
        builder.Property(x => x.FailureReason).HasColumnName("failure_reason");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");

        builder.HasMany(x => x.Detections)
            .WithOne()
            .HasForeignKey("analysis_id")
            .IsRequired();

        builder.OwnsOne(x => x.Ocr, ocr =>
        {
            ocr.Property(x => x.Text).HasColumnName("ocr_text");
            ocr.Property(x => x.Languages).HasColumnName("ocr_languages");
            ocr.Property(x => x.DurationMs).HasColumnName("ocr_duration_ms");
        });

        builder.HasIndex(x => x.ImageId).IsUnique();
    }
}
