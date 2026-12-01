using AgroLens.Vision.Domain.Analyses;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgroLens.Vision.Infrastructure.Data.Configurations;

internal sealed class DetectionConfiguration : IEntityTypeConfiguration<Detection>
{
    public void Configure(EntityTypeBuilder<Detection> builder)
    {
        builder.ToTable("detections");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.ClassName).HasColumnName("class_name").IsRequired();
        builder.Property(x => x.Confidence).HasColumnName("confidence").IsRequired();
        builder.Property(x => x.X).HasColumnName("x").IsRequired();
        builder.Property(x => x.Y).HasColumnName("y").IsRequired();
        builder.Property(x => x.Width).HasColumnName("width").IsRequired();
        builder.Property(x => x.Height).HasColumnName("height").IsRequired();
    }
}
