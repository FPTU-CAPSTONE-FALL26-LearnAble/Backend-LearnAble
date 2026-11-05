using System.Text.Json.Serialization;

namespace LearnAble.BE.API.Models.RequestModel;

public sealed class ExamResultQueryRequestModel
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class AssignExamGraderRequestModel
{
    public Guid LecturerId { get; set; }
    public string? Note { get; set; }
}
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class GradeEssayRequestModel
{
    public decimal? Score { get; set; }
    public string? Feedback { get; set; }
}
