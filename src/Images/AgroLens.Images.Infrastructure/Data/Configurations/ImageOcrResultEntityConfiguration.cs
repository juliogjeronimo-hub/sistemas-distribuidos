using AgroLens.Images.Domain.Images;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgroLens.Images.Infrastructure.Data.Configurations;

internal sealed class ImageOcrResultEntityConfiguration : IEntityTypeConfiguration<ImageOcrResultEntity>
{
    public void Configure(EntityTypeBuilder<ImageOcrResultEntity> builder)
    {
        builder.ToTable("image_ocr_results");

        builder.HasKey(o => o.ImageId);

        builder.Property(o => o.ImageId)
            .HasColumnName("image_id")
            .ValueGeneratedNever();

        builder.Property(o => o.Text)
            .HasColumnName("text");

        builder.Property(o => o.Languages)
            .HasColumnName("languages");

        builder.Property(o => o.CreatedAt)
            .HasColumnName("created_at");

        builder.HasOne<Image>()
            .WithMany()
            .HasForeignKey(o => o.ImageId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
