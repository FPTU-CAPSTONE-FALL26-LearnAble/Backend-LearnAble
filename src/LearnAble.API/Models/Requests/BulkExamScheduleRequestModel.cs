using System.Text.Json.Serialization;

namespace LearnAble.BE.API.Models.RequestModel;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class BulkExamScheduleRequestModel
{
    public Guid RequestId { get; set; }
    public Guid ExamSubjectId { get; set; }
    public string Name { get; set; } = "";
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    public DateTimeOffset EntryOpensAt { get; set; }
    public DateTimeOffset EntryClosesAt { get; set; }
    public List<Guid> RoomIds { get; set; } = [];
    public List<BulkExamStudentRequestModel> Students { get; set; } = [];
    public List<Guid> LecturerIds { get; set; } = [];
    public Guid? InvigilationSlotId { get; set; }
    public int InvigilatorsPerRoom { get; set; } = 2;
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class CreateBulkExamScheduleRequestModel : BulkExamScheduleRequestModel
{
    public string ExpectedPlanHash { get; set; } = "";
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class BulkExamStudentRequestModel
{
    public Guid StudentId { get; set; }
    public int ExtraTimeMinutes { get; set; }
    public string? AccommodationNotes { get; set; }
}
