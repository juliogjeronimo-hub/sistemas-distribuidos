using AgroLens.Images.Domain.Images;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgroLens.Images.Infrastructure.Data.Configurations;

internal sealed class ImageConfiguration : IEntityTypeConfiguration<Image>
{
    public void Configure(EntityTypeBuilder<Image> builder)
    {
        builder.ToTable("images");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.StorageKey).HasColumnName("storage_key").IsRequired();
        builder.Property(x => x.ContentType).HasColumnName("content_type").IsRequired();
        builder.Property(x => x.SizeBytes).HasColumnName("size_bytes");
        builder.Property(x => x.Sha256).HasColumnName("sha256").HasColumnType("char(64)").IsRequired();
        builder.Property(x => x.CapturedAt).HasColumnName("captured_at");
        builder.Property(x => x.CapturedAtSource).HasColumnName("captured_at_source").HasConversion<string>().IsRequired();
        builder.Property(x => x.UploadedAt).HasColumnName("uploaded_at");
        builder.Property(x => x.UploadedBy).HasColumnName("uploaded_by").IsRequired();
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().IsRequired();
        builder.Property(x => x.ProcessingError).HasColumnName("processing_error");
        builder.Property(x => x.ProcessingStartedAt).HasColumnName("processing_started_at");
        builder.Property(x => x.ProcessedAt).HasColumnName("processed_at");

        builder.Ignore(x => x.Detections);
        builder.Ignore(x => x.Ocr);

        builder.Property<uint>("xmin").IsRowVersion();

        builder.HasIndex(x => x.StorageKey).IsUnique();
        builder.HasIndex(x => x.CapturedAt);
    }
}
