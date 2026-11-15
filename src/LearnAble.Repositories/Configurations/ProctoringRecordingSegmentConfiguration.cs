using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public sealed class ProctoringRecordingSegmentConfiguration : IEntityTypeConfiguration<ProctoringRecordingSegment>
{
    public void Configure(EntityTypeBuilder<ProctoringRecordingSegment> builder)
    {
        builder.ToTable("proctoring_recording_segment", table =>
        {
            table.HasCheckConstraint("ck_proctoring_segment_values", "sequence_number > 0 AND sequence_number <= 10000 AND expected_size_bytes > 0 AND started_offset_ms >= 0 AND duration_ms > 0");
            table.HasCheckConstraint("ck_proctoring_segment_checksum", "checksum_sha256 ~ '^[0-9a-f]{64}$'");
            table.HasCheckConstraint("ck_proctoring_segment_verified", "status <> 'Ready' OR (verified_at IS NOT NULL AND verified_size_bytes IS NOT NULL AND verified_duration_ms IS NOT NULL AND verified_size_bytes = expected_size_bytes AND verified_duration_ms > 0)");
        });
        builder.HasKey(segment => segment.SegmentId);
        foreach (var property in builder.Metadata.GetProperties())
        {
            property.SetColumnName(System.Text.RegularExpressions.Regex.Replace(property.Name, "([a-z0-9])([A-Z])", "$1_$2").ToLowerInvariant());
        }
        builder.Property(segment => segment.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(segment => segment.ContentType).HasMaxLength(100);
        builder.Property(segment => segment.ChecksumSha256).HasMaxLength(64);
        builder.Property(segment => segment.UploadObjectKey).HasMaxLength(1000);
        builder.Property(segment => segment.ObjectKey).HasMaxLength(1000);
        builder.Property(segment => segment.StorageVersionId).HasMaxLength(1024);
        builder.Property(segment => segment.FailureCode).HasMaxLength(80);
        builder.Property(segment => segment.Revision).IsConcurrencyToken();
        builder.HasOne(segment => segment.Recording).WithMany().HasForeignKey(segment => segment.RecordingId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(segment => new { segment.RecordingId, segment.SequenceNumber }).IsUnique();
        builder.HasIndex(segment => new { segment.Status, segment.UploadUrlExpiresAt });
    }
}
