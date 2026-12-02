using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using DetectionEntity = AgroLens.Vision.Domain.Analyses.Detection;

namespace AgroLens.Vision.Infrastructure.Data.Configurations;

internal sealed class DetectionConfiguration : IEntityTypeConfiguration<DetectionEntity>
{
    public void Configure(EntityTypeBuilder<DetectionEntity> builder)
    {
        builder.ToTable("detections");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.ClassName).HasColumnName("class_name").HasMaxLength(100).IsRequired();
        builder.Property(x => x.Confidence).HasColumnName("confidence").IsRequired();
        builder.Property(x => x.X).HasColumnName("x").IsRequired();
        builder.Property(x => x.Y).HasColumnName("y").IsRequired();
        builder.Property(x => x.Width).HasColumnName("width").IsRequired();
        builder.Property(x => x.Height).HasColumnName("height").IsRequired();
    }
}
