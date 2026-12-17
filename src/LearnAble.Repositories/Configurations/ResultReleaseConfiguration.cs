using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public sealed class ResultReleaseEventConfiguration : IEntityTypeConfiguration<ResultReleaseEvent>
{
    public void Configure(EntityTypeBuilder<ResultReleaseEvent> b)
    {
        b.ToTable("result_release_event"); b.HasKey(x => x.EventId);
        b.Property(x => x.SourceType).HasMaxLength(20);
        b.Property(x => x.Name).HasMaxLength(500);
        b.HasIndex(x => new { x.SourceType, x.SourceId, x.ReleaseRevision }).IsUnique();
        b.HasOne<University>().WithMany().HasForeignKey(x => x.UniversityId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.ReleasedBy).OnDelete(DeleteBehavior.Restrict);
    }
}
public sealed class ResultReleaseDeliveryConfiguration : IEntityTypeConfiguration<ResultReleaseDelivery>
{
    public void Configure(EntityTypeBuilder<ResultReleaseDelivery> b)
    {
        b.ToTable("result_release_delivery"); b.HasKey(x => x.DeliveryId);
        b.HasOne(x => x.Event).WithMany().HasForeignKey(x => x.EventId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
        b.Property(x => x.Channel).HasMaxLength(20); b.Property(x => x.Status).HasMaxLength(20);
        b.Property(x => x.FailureCode).HasMaxLength(100); b.Property(x => x.ProviderMessageId).HasMaxLength(500);
        b.Property(x => x.LeaseId).IsConcurrencyToken();
        b.HasIndex(x => new { x.EventId, x.StudentId, x.Channel }).IsUnique();
        b.HasIndex(x => new { x.Status, x.AvailableAt, x.PublishedAt });
    }
}
