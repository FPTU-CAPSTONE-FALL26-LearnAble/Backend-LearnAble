using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;
public sealed class StudentExamSheetConfiguration : IEntityTypeConfiguration<StudentExamSheet>
{
    public void Configure(EntityTypeBuilder<StudentExamSheet> builder)
    {
        builder.ToTable("student_exam_sheet");
        builder.Property(sheet => sheet.AbsentAt).HasColumnName("absent_at");
        builder.Property(sheet => sheet.AbsentBy).HasColumnName("absent_by");
        builder.Property(sheet => sheet.AbsenceRecordedAutomatically).HasColumnName("absence_recorded_automatically");
        builder.Property(sheet => sheet.AttendanceRevision).IsRowVersion().HasColumnName("xmin");
        builder.HasOne<AppUser>().WithMany().HasForeignKey(sheet => sheet.AbsentBy).OnDelete(DeleteBehavior.Restrict);
        builder.HasKey(x => x.StudentExamSheetId);
        builder.Property(x => x.StudentExamSheetId).HasColumnName("student_exam_sheet_id");
        builder.Property(x => x.EnrollmentId).HasColumnName("enrollment_id");
        builder.Property(x => x.SeatId).HasColumnName("seat_id");
        builder.Property(x => x.CheckedInAt).HasColumnName("checked_in_at");
        builder.Property(x => x.CheckedInBy).HasColumnName("checked_in_by");
        builder.Property(x => x.CheckedOutAt).HasColumnName("checked_out_at");
        builder.Property(x => x.CheckedOutBy).HasColumnName("checked_out_by");
        builder.Property(x => x.AttendanceStatus).HasColumnName("attendance_status").HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.Notes).HasColumnName("notes").HasMaxLength(2000);
        builder.HasOne(x => x.Enrollment).WithMany().HasForeignKey(x => x.EnrollmentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Seat).WithMany().HasForeignKey(x => x.SeatId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.EnrollmentId).IsUnique();
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.CheckedInBy).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.CheckedOutBy).OnDelete(DeleteBehavior.Restrict);
    }
}
