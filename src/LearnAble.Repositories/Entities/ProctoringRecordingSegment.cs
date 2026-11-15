using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Entities;

public sealed class ProctoringRecordingSegment
{
    public Guid SegmentId { get; set; } = Guid.NewGuid();
    public Guid RecordingId { get; set; }
    public int SequenceNumber { get; set; }
    public ProctoringSegmentStatus Status { get; set; } = ProctoringSegmentStatus.PendingUpload;
    public string ContentType { get; set; } = "video/mp4";
    public long ExpectedSizeBytes { get; set; }
    public long? VerifiedSizeBytes { get; set; }
    public string ChecksumSha256 { get; set; } = "";
    public long StartedOffsetMs { get; set; }
    public long DurationMs { get; set; }
    public long? VerifiedDurationMs { get; set; }
    public string UploadObjectKey { get; set; } = "";
    public string ObjectKey { get; set; } = "";
    public string? StorageVersionId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UploadUrlExpiresAt { get; set; }
    public DateTimeOffset? VerifiedAt { get; set; }
    public DateTimeOffset? UploadDeletedAt { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    public string? FailureCode { get; set; }
    public Guid Revision { get; set; } = Guid.NewGuid();
    public ProctoringRecording Recording { get; set; } = null!;
}
