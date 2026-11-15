using System.Text.Json.Serialization;

namespace LearnAble.BE.API.Models.RequestModel;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class ProctoringConsentRequestModel
{
    public bool Accepted { get; set; }
    public string PolicyVersion { get; set; } = "";
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class CreateProctoringRecordingRequestModel
{
    public Guid ClientRecordingId { get; set; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class RegisterProctoringSegmentRequestModel
{
    public int SequenceNumber { get; set; }
    public string ContentType { get; set; } = "video/mp4";
    public long SizeBytes { get; set; }
    public string Sha256 { get; set; } = "";
    public long StartedOffsetMs { get; set; }
    public long DurationMs { get; set; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class CompleteProctoringRecordingRequestModel
{
    public int? LastSequenceNumber { get; set; }
}

public sealed class ProctoringPageRequestModel
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}
