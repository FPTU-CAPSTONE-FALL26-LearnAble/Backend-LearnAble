using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;
public sealed class ExamRoomConfiguration : IEntityTypeConfiguration<ExamRoom>
{
    public void Configure(EntityTypeBuilder<ExamRoom> builder)
    {
        builder.ToTable("exam_room");
        builder.HasKey(x => x.ExamRoomId);
        builder.Property(x => x.ExamRoomId).HasColumnName("exam_room_id");
        builder.Property(x => x.UniversityId).HasColumnName("university_id");
        builder.Property(x => x.RoomCode).HasColumnName("room_code").HasMaxLength(40).IsRequired();
        builder.Property(x => x.Name).HasColumnName("name").HasMaxLength(250).IsRequired();
        builder.Property(x => x.Building).HasColumnName("building").HasMaxLength(100);
        builder.Property(x => x.Floor).HasColumnName("floor");
        builder.Property(x => x.IsActive).HasColumnName("is_active");
        builder.HasOne(x => x.University).WithMany().HasForeignKey(x => x.UniversityId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.UniversityId, x.RoomCode }).IsUnique();
    }
}
