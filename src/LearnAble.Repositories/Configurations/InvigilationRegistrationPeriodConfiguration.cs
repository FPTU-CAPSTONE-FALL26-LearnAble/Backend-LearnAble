using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public sealed class InvigilationRegistrationPeriodConfiguration : IEntityTypeConfiguration<InvigilationRegistrationPeriod>
{
    public void Configure(EntityTypeBuilder<InvigilationRegistrationPeriod> builder)
    {
        builder.ToTable("invigilation_registration_period", table =>
        {
            table.HasCheckConstraint("ck_invigilation_period_dates", "exam_from_date <= exam_to_date AND registration_opens_at < registration_closes_at");
            table.HasCheckConstraint("ck_invigilation_period_status", "status IN ('Draft','Open','Closed','Cancelled')");
        });
        builder.HasKey(period => period.PeriodId);
        builder.Property(period => period.PeriodId).HasColumnName("period_id");
        builder.Property(period => period.UniversityId).HasColumnName("university_id");
        builder.Property(period => period.SemesterId).HasColumnName("semester_id");
        builder.Property(period => period.Name).HasColumnName("name").HasMaxLength(250).IsRequired();
        builder.Property(period => period.Description).HasColumnName("description").HasMaxLength(4000);
        builder.Property(period => period.ExamFromDate).HasColumnName("exam_from_date");
        builder.Property(period => period.ExamToDate).HasColumnName("exam_to_date");
        builder.Property(period => period.RegistrationOpensAt).HasColumnName("registration_opens_at");
        builder.Property(period => period.RegistrationClosesAt).HasColumnName("registration_closes_at");
        builder.Property(period => period.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20);
        builder.Property(period => period.CreatedBy).HasColumnName("created_by");
        builder.Property(period => period.CreatedAt).HasColumnName("created_at");
        builder.Property(period => period.UpdatedAt).HasColumnName("updated_at");
        builder.Property(period => period.Revision).HasColumnName("revision").IsConcurrencyToken();
        builder.HasOne<University>().WithMany().HasForeignKey(period => period.UniversityId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(period => period.Semester).WithMany().HasForeignKey(period => period.SemesterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(period => period.CreatedBy).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(period => new { period.UniversityId, period.SemesterId, period.Status });
    }
}
