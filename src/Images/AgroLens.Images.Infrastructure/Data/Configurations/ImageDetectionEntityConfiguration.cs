using AgroLens.Images.Domain.Images;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgroLens.Images.Infrastructure.Data.Configurations;

internal sealed class ImageDetectionEntityConfiguration : IEntityTypeConfiguration<ImageDetectionEntity>
{
    public void Configure(EntityTypeBuilder<ImageDetectionEntity> builder)
    {
        builder.ToTable("image_detections");

        builder.HasKey(d => d.Id);

        builder.Property(d => d.Id)
            .HasColumnName("id")
            .UseIdentityByDefaultColumn();

        builder.Property(d => d.ImageId)
            .HasColumnName("image_id")
            .ValueGeneratedNever();

        builder.HasIndex(d => d.ImageId)
            .HasDatabaseName("IX_image_detections_image_id");

        builder.Property(d => d.ClassName)
            .HasColumnName("class_name");

        builder.Property(d => d.Confidence)
            .HasColumnName("confidence");

        builder.Property(d => d.X)
            .HasColumnName("x");

        builder.Property(d => d.Y)
            .HasColumnName("y");

        builder.Property(d => d.Width)
            .HasColumnName("width");

        builder.Property(d => d.Height)
            .HasColumnName("height");

        builder.HasOne<Image>()
            .WithMany()
            .HasForeignKey(d => d.ImageId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
