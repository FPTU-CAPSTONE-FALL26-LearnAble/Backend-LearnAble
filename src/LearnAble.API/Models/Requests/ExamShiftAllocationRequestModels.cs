using System.Text.Json.Serialization;

namespace LearnAble.BE.API.Models.RequestModel;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class ExamShiftAllocationRequestModel
{
    public Guid RequestId { get; set; }
    public List<BulkExamStudentRequestModel> Students { get; set; } = [];
    public List<Guid> LecturerIds { get; set; } = [];
    public int InvigilatorsPerRoom { get; set; } = 2;
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class ApplyExamShiftAllocationRequestModel : ExamShiftAllocationRequestModel
{
    public string ExpectedPlanHash { get; set; } = "";
}

public sealed class ExamInvigilatorQueryRequestModel
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public string? Search { get; set; }
}

public sealed class ExamInvigilatorImportRequestModel
{
    public IFormFile File { get; set; } = null!;
}
