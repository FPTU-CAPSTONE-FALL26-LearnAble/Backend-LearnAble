using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public sealed class ExamAttemptIntegrityEventConfiguration : IEntityTypeConfiguration<ExamAttemptIntegrityEvent>
{
    public void Configure(EntityTypeBuilder<ExamAttemptIntegrityEvent> builder)
    {
        builder.ToTable("exam_attempt_integrity_event", table =>
        {
            table.HasCheckConstraint("ck_integrity_event_type", "event_type IN ('Reported','Dismissed','Invalidated')");
            table.HasCheckConstraint("ck_integrity_event_values", "length(trim(reason)) > 0 AND request_hash ~ '^[0-9a-f]{64}$' AND (attempt_offset_ms IS NULL OR attempt_offset_ms >= 0)");
            table.HasCheckConstraint("ck_integrity_event_kind", "(event_type = 'Reported' AND report_kind IS NOT NULL AND report_kind IN ('Suspected','Observed')) OR (event_type <> 'Reported' AND report_kind IS NULL AND attempt_offset_ms IS NULL)");
        });
        builder.Property(entry => entry.Source).HasMaxLength(16).HasDefaultValue("Manual");
        builder.Property(entry => entry.ReasonCode).HasMaxLength(64);
        builder.ToTable("exam_attempt_integrity_event", table => table.HasCheckConstraint("ck_integrity_event_source",
            "(source = 'Manual' AND actor_id IS NOT NULL) OR (source = 'System' AND actor_id IS NULL AND event_type = 'Reported' AND reason_code IN ('APP_SIGNAL_LOST','CAMERA_UNAVAILABLE','MULTIPLE_PERSONS'))"));
        builder.HasKey(entry => entry.EventId);
        builder.Property(entry => entry.EventType).HasConversion<string>().HasMaxLength(30);
        builder.Property(entry => entry.ReportKind).HasConversion<string>().HasMaxLength(30);
        builder.Property(entry => entry.Reason).HasMaxLength(2000);
        builder.Property(entry => entry.RequestHash).HasMaxLength(64);
        builder.HasOne(entry => entry.Review).WithMany().HasForeignKey(entry => entry.AttemptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(entry => entry.Actor).WithMany().HasForeignKey(entry => entry.ActorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(entry => new { entry.AttemptId, entry.OperationId }).IsUnique();
        builder.HasIndex(entry => new { entry.AttemptId, entry.CreatedAt, entry.EventId });
        foreach (var property in builder.Metadata.GetProperties())
        {
            property.SetColumnName(System.Text.RegularExpressions.Regex.Replace(property.Name, "([a-z0-9])([A-Z])", "$1_$2").ToLowerInvariant());
        }
    }
}
