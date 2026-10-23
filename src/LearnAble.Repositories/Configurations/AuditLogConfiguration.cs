using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace LearnAble.BE.Repositories.Configurations;
public class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> b)
    {
        b.ToTable("audit_log");
        b.Property(e => e.Id).HasColumnName("id");
        b.Property(e => e.ActorId).HasColumnName("actor_id");
        b.Property(e => e.Action).HasColumnName("action").IsRequired().HasMaxLength(80);
        b.Property(e => e.EntityType).HasColumnName("entity_type").IsRequired().HasMaxLength(80);
        b.Property(e => e.EntityId).HasColumnName("entity_id");
        b.Property(e => e.Changes).HasColumnName("changes").IsRequired().HasColumnType("jsonb");
        b.Property(e => e.OccurredAt).HasColumnName("occurred_at");
        b.HasKey(e => e.Id);
        b.HasOne<AppUser>().WithMany().HasForeignKey(e => e.ActorId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(e => new { e.EntityType, e.EntityId, e.OccurredAt });
    }
}
