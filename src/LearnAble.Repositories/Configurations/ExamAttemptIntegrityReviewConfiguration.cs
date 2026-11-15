using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public sealed class ExamAttemptIntegrityReviewConfiguration : IEntityTypeConfiguration<ExamAttemptIntegrityReview>
{
    public void Configure(EntityTypeBuilder<ExamAttemptIntegrityReview> builder)
    {
        builder.ToTable("exam_attempt_integrity_review", table =>
        {
            table.HasCheckConstraint("ck_integrity_review_status", "status IN ('PendingReview','Dismissed','Invalidated')");
            table.HasCheckConstraint("ck_integrity_review_resolution", "(status = 'PendingReview' AND resolved_at IS NULL AND resolved_by IS NULL AND decision_reason IS NULL) OR (status <> 'PendingReview' AND resolved_at IS NOT NULL AND resolved_by IS NOT NULL AND decision_reason IS NOT NULL AND length(trim(decision_reason)) > 0)");
        });
        builder.HasKey(review => review.AttemptId);
        builder.Property(review => review.Status).HasConversion<string>().HasMaxLength(30);
        builder.Property(review => review.Revision).IsConcurrencyToken();
        builder.Property(review => review.DecisionReason).HasMaxLength(2000);
        builder.HasOne(review => review.Attempt).WithOne(attempt => attempt.IntegrityReview).HasForeignKey<ExamAttemptIntegrityReview>(review => review.AttemptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<University>().WithMany().HasForeignKey(review => review.UniversityId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(review => review.ResolvedBy).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(review => new { review.UniversityId, review.Status, review.UpdatedAt });
        foreach (var property in builder.Metadata.GetProperties())
        {
            property.SetColumnName(System.Text.RegularExpressions.Regex.Replace(property.Name, "([a-z0-9])([A-Z])", "$1_$2").ToLowerInvariant());
        }
    }
}
