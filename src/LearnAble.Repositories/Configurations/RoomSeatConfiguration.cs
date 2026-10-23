using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;
public sealed class RoomSeatConfiguration : IEntityTypeConfiguration<RoomSeat>
{
    public void Configure(EntityTypeBuilder<RoomSeat> builder)
    {
        builder.ToTable("room_seat");
        builder.HasKey(x => x.SeatId);
        builder.Property(x => x.SeatId).HasColumnName("seat_id");
        builder.Property(x => x.ExamRoomId).HasColumnName("exam_room_id");
        builder.Property(x => x.SeatCode).HasColumnName("seat_code").HasMaxLength(40).IsRequired();
        builder.Property(x => x.RowNumber).HasColumnName("row_number");
        builder.Property(x => x.ColumnNumber).HasColumnName("column_number");
        builder.Property(x => x.IsAvailable).HasColumnName("is_available");
        builder.Property(x => x.HasComputer).HasColumnName("has_computer");
        builder.Property(x => x.HasCamera).HasColumnName("has_camera");
        builder.Property(x => x.Notes).HasColumnName("notes").HasMaxLength(2000);
        builder.HasOne(x => x.ExamRoom).WithMany().HasForeignKey(x => x.ExamRoomId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.ExamRoomId, x.SeatCode }).IsUnique();
        builder.HasIndex(x => new { x.ExamRoomId, x.RowNumber, x.ColumnNumber }).IsUnique();
        builder.ToTable(t => t.HasCheckConstraint("ck_room_seat_position", "row_number > 0 AND column_number > 0"));
    }
}
