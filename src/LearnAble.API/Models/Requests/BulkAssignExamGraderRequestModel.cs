using System.Text.Json.Serialization;

namespace LearnAble.BE.API.Models.RequestModel;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class BulkAssignExamGraderRequestModel
{
    public Guid LecturerId { get; set; }
    public bool OverwriteExisting { get; set; }
    public string? Note { get; set; }
}
