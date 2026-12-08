using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public sealed class DesktopReleaseConfiguration : IEntityTypeConfiguration<DesktopRelease>
{
    public void Configure(EntityTypeBuilder<DesktopRelease> b)
    {
        b.ToTable("desktop_release");
        b.HasKey(x => x.DesktopReleaseId);
        b.Property(x => x.DesktopReleaseId).HasColumnName("desktop_release_id");
        b.Property(x => x.Platform).HasColumnName("platform").HasMaxLength(30);
        b.Property(x => x.Version).HasColumnName("version").HasMaxLength(50);
        b.Property(x => x.FileName).HasColumnName("file_name").HasMaxLength(255);
        b.Property(x => x.Bucket).HasColumnName("bucket").HasMaxLength(255);
        b.Property(x => x.ObjectKey).HasColumnName("object_key").HasMaxLength(500);
        b.Property(x => x.SizeBytes).HasColumnName("size_bytes");
        b.Property(x => x.Sha256).HasColumnName("sha256").HasMaxLength(64);
        b.Property(x => x.ReleaseNotes).HasColumnName("release_notes").HasMaxLength(4000);
        b.Property(x => x.IsRequired).HasColumnName("is_required");
        b.Property(x => x.IsPublished).HasColumnName("is_published");
        b.Property(x => x.CreatedAt).HasColumnName("created_at");
        b.Property(x => x.PublishedAt).HasColumnName("published_at");
        b.Property(x => x.CreatedBy).HasColumnName("created_by");
        b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.Platform, x.Version }).IsUnique();
        b.HasIndex(x => x.Platform).IsUnique().HasFilter("is_published = true");
    }
}
