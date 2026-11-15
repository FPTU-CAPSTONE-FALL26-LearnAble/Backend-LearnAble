using System.Text.Json.Serialization;

namespace LearnAble.BE.API.Models.RequestModel;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class ReportExamIntegrityRequestModel
{
    public Guid OperationId { get; set; }
    public string ReportKind { get; set; } = "";
    public string Reason { get; set; } = "";
    public long? AttemptOffsetMs { get; set; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class ResolveExamIntegrityRequestModel
{
    public Guid OperationId { get; set; }
    public string Decision { get; set; } = "";
    public string Reason { get; set; } = "";
}

public sealed class ExamIntegrityQueryRequestModel
{
    public string? Status { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}
