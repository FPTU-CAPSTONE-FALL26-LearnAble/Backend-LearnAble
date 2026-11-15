using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public sealed class ExamActivityLogConfiguration : IEntityTypeConfiguration<ExamActivityLog>
{
    public void Configure(EntityTypeBuilder<ExamActivityLog> builder)
    {
        var allowedTypes = string.Join(",", ExamActivityEventCodes.All.Select(code => "'" + code + "'"));
        builder.ToTable("exam_activity_log", table =>
        {
            table.HasCheckConstraint("ck_activity_event_type", "event_type IN (" + allowedTypes + ")");
            table.HasCheckConstraint("ck_activity_event_values", "sequence_number > 0 AND sequence_number <= 1000000000 AND client_elapsed_ms >= 0 AND client_elapsed_ms <= 604800000 AND (attempt_offset_ms IS NULL OR attempt_offset_ms >= 0)");
            table.HasCheckConstraint("ck_activity_event_hash", "event_hash ~ '^[0-9a-f]{64}$'");
            table.HasCheckConstraint("ck_activity_event_metadata", "jsonb_typeof(metadata) = 'object' AND octet_length(metadata::text) <= 4096");
            table.HasCheckConstraint("ck_activity_event_time_basis", "time_basis IN ('ServerAnchored','ClientReported','Unknown')");
        });
        builder.HasKey(activity => activity.ActivityId);
        foreach (var property in builder.Metadata.GetProperties())
        {
            property.SetColumnName(System.Text.RegularExpressions.Regex.Replace(property.Name, "([a-z0-9])([A-Z])", "$1_$2").ToLowerInvariant());
        }
        builder.Property(activity => activity.EventType).HasConversion(type => ExamActivityEventCodes.ToCode(type), code => ExamActivityEventCodes.Parse(code)).HasMaxLength(60);
        builder.Property(activity => activity.Metadata).HasColumnType("jsonb");
        builder.Property(activity => activity.EventHash).HasMaxLength(64);
        builder.Property(activity => activity.TimeBasis).HasMaxLength(30);
        builder.HasOne(activity => activity.Session).WithMany().HasForeignKey(activity => new { activity.SessionId, activity.AttemptId })
            .HasPrincipalKey(session => new { session.SessionId, session.AttemptId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(activity => activity.Attempt).WithMany().HasForeignKey(activity => activity.AttemptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(activity => activity.Question).WithMany().HasForeignKey(activity => new { activity.AttemptId, activity.ExamQuestionId })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(activity => new { activity.AttemptId, activity.ClientEventId }).IsUnique();
        builder.HasIndex(activity => new { activity.SessionId, activity.SequenceNumber }).IsUnique();
        builder.HasIndex(activity => new { activity.AttemptId, activity.AttemptOffsetMs, activity.ActivityId });
        builder.HasIndex(activity => new { activity.AttemptId, activity.EventType, activity.ReceivedAt });
    }
}
