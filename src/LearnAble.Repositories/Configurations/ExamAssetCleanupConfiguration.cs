using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public sealed class ExamAssetCleanupConfiguration : IEntityTypeConfiguration<ExamAssetCleanup>
{
    public void Configure(EntityTypeBuilder<ExamAssetCleanup> b)
    {
        b.ToTable("exam_asset_cleanup");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.Bucket).HasColumnName("bucket").HasMaxLength(255);
        b.Property(x => x.ObjectKey).HasColumnName("object_key").HasMaxLength(1024);
        b.Property(x => x.NextAttemptAt).HasColumnName("next_attempt_at");
        b.Property(x => x.Attempts).HasColumnName("attempts");
        b.HasIndex(x => new { x.Bucket, x.ObjectKey }).IsUnique();
        b.HasIndex(x => x.NextAttemptAt);
    }
}
