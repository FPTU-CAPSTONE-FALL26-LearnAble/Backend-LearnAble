using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace LearnAble.BE.Repositories.Configurations;

public sealed class ExamAttemptSignalIncidentConfiguration : IEntityTypeConfiguration<ExamAttemptSignalIncident>
{
    public void Configure(EntityTypeBuilder<ExamAttemptSignalIncident> builder)
    {
        builder.ToTable("exam_attempt_signal_incident", table => table.HasCheckConstraint("ck_signal_times",
            "detected_at >= last_seen_at AND (recovered_at IS NULL OR recovered_at > last_seen_at) AND (recovered_at IS NULL OR ended_at IS NULL)"));
        builder.HasKey(item => item.IncidentId);
        builder.HasOne(item => item.Attempt).WithMany().HasForeignKey(item => item.AttemptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ExamAttemptIntegrityEvent>().WithMany().HasForeignKey(item => item.IntegrityEventId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(item => new { item.AttemptId, item.LastSeenAt }).IsUnique();
        builder.HasIndex(item => item.AttemptId).IsUnique().HasFilter("recovered_at IS NULL AND ended_at IS NULL");
        foreach (var property in builder.Metadata.GetProperties())
        {
            property.SetColumnName(System.Text.RegularExpressions.Regex.Replace(property.Name, "([a-z0-9])([A-Z])", "$1_$2").ToLowerInvariant());
        }
    }
}
