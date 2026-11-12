using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;
public sealed class ExamShiftConfiguration : IEntityTypeConfiguration<ExamShift>
{
    public void Configure(EntityTypeBuilder<ExamShift> builder)
    {
        builder.ToTable("exam_shift");
        builder.Property(x => x.SharedExamSubjectId).HasColumnName("shared_exam_subject_id");
        builder.HasOne(x => x.SharedExamSubject).WithMany().HasForeignKey(x => x.SharedExamSubjectId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(x => x.PublishedAt).HasColumnName("published_at");
        builder.Property(x => x.OpenedAt).HasColumnName("opened_at");
        builder.Property(x => x.OpenedBy).HasColumnName("opened_by");
        builder.Property(x => x.Revision).IsRowVersion().HasColumnName("xmin");
        builder.HasKey(x => x.ExamShiftId);
        builder.Property(x => x.ExamShiftId).HasColumnName("exam_shift_id");
        builder.Property(x => x.ExamRoomId).HasColumnName("exam_room_id");
        builder.Property(x => x.Name).HasColumnName("name").HasMaxLength(250).IsRequired();
        builder.Property(x => x.StartsAt).HasColumnName("starts_at");
        builder.Property(x => x.EndsAt).HasColumnName("ends_at");
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(30);
        builder.HasOne(x => x.ExamRoom).WithMany().HasForeignKey(x => x.ExamRoomId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.ExamRoomId, x.StartsAt, x.EndsAt });
        builder.ToTable(t => t.HasCheckConstraint("ck_exam_shift_time", "starts_at < ends_at"));
    }
}
