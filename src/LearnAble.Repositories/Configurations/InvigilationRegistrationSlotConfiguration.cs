using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public sealed class InvigilationRegistrationSlotConfiguration : IEntityTypeConfiguration<InvigilationRegistrationSlot>
{
    public void Configure(EntityTypeBuilder<InvigilationRegistrationSlot> builder)
    {
        builder.ToTable("invigilation_registration_slot", table => table.HasCheckConstraint("ck_invigilation_slot_times", "starts_at < ends_at"));
        builder.HasKey(slot => slot.SlotId);
        builder.Property(slot => slot.SlotId).HasColumnName("slot_id");
        builder.Property(slot => slot.PeriodId).HasColumnName("period_id");
        builder.Property(slot => slot.Name).HasColumnName("name").HasMaxLength(250).IsRequired();
        builder.Property(slot => slot.StartsAt).HasColumnName("starts_at");
        builder.Property(slot => slot.EndsAt).HasColumnName("ends_at");
        builder.Property(slot => slot.CreatedAt).HasColumnName("created_at");
        builder.Property(slot => slot.UpdatedAt).HasColumnName("updated_at");
        builder.Property(slot => slot.Revision).HasColumnName("revision").IsConcurrencyToken();
        builder.HasOne(slot => slot.Period).WithMany().HasForeignKey(slot => slot.PeriodId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(slot => new { slot.PeriodId, slot.StartsAt, slot.EndsAt }).IsUnique();
    }
}
