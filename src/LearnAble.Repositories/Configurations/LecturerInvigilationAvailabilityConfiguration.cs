using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public sealed class LecturerInvigilationAvailabilityConfiguration : IEntityTypeConfiguration<LecturerInvigilationAvailability>
{
    public void Configure(EntityTypeBuilder<LecturerInvigilationAvailability> builder)
    {
        builder.ToTable("lecturer_invigilation_availability");
        builder.HasKey(availability => new { availability.SlotId, availability.LecturerId });
        builder.Property(availability => availability.SlotId).HasColumnName("slot_id");
        builder.Property(availability => availability.LecturerId).HasColumnName("lecturer_id");
        builder.Property(availability => availability.RegisteredAt).HasColumnName("registered_at");
        builder.Property(availability => availability.Revision).HasColumnName("revision").IsConcurrencyToken();
        builder.HasOne(availability => availability.Slot).WithMany().HasForeignKey(availability => availability.SlotId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(availability => availability.Lecturer).WithMany().HasForeignKey(availability => availability.LecturerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(availability => availability.LecturerId);
    }
}
