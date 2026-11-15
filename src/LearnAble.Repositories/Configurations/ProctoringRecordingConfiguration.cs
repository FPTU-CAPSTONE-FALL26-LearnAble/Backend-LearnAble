using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public sealed class ProctoringRecordingConfiguration : IEntityTypeConfiguration<ProctoringRecording>
{
    public void Configure(EntityTypeBuilder<ProctoringRecording> builder)
    {
        builder.ToTable("proctoring_recording", table =>
        {
            table.HasCheckConstraint("ck_proctoring_recording_sequence", "last_sequence_number IS NULL OR (last_sequence_number >= 0 AND last_sequence_number <= 10000)");
            table.HasCheckConstraint("ck_proctoring_recording_dates", "expires_at > started_at AND (completed_at IS NULL OR completed_at >= started_at)");
        });
        builder.HasKey(recording => recording.RecordingId);
        foreach (var property in builder.Metadata.GetProperties())
        {
            property.SetColumnName(System.Text.RegularExpressions.Regex.Replace(property.Name, "([a-z0-9])([A-Z])", "$1_$2").ToLowerInvariant());
        }
        builder.Property(recording => recording.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(recording => recording.StorageBucket).HasMaxLength(255);
        builder.Property(recording => recording.StoragePrefix).HasMaxLength(500);
        builder.Property(recording => recording.Revision).IsConcurrencyToken();
        builder.HasOne(recording => recording.Attempt).WithMany().HasForeignKey(recording => recording.AttemptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<University>().WithMany().HasForeignKey(recording => recording.UniversityId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(recording => new { recording.AttemptId, recording.ClientRecordingId }).IsUnique();
        builder.HasIndex(recording => new { recording.Status, recording.ExpiresAt });
    }
}
