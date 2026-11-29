using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public sealed class ExamShiftImageConfiguration : IEntityTypeConfiguration<ExamShiftImage>
{
    public void Configure(EntityTypeBuilder<ExamShiftImage> builder)
    {
        builder.ToTable("exam_shift_image");
        builder.HasKey(image => image.ExamShiftId);
        builder.Property(image => image.ExamShiftId).HasColumnName("exam_shift_id");
        builder.Property(image => image.Bucket).HasColumnName("bucket").HasMaxLength(255);
        builder.Property(image => image.ObjectKey).HasColumnName("object_key").HasMaxLength(1024);
        builder.HasOne(image => image.ExamShift).WithOne().HasForeignKey<ExamShiftImage>(image => image.ExamShiftId);
    }
}
