namespace LearnAble.BE.API.Models.ResponseModel;

public sealed record BulkScheduleIssueResponseModel(string Code, string ResourceType, Guid? ResourceId, Guid? ConflictingScheduleId, string Message);
public sealed record BulkScheduleStudentResponseModel(Guid StudentId, string StudentName, Guid SeatId, string SeatCode,
    int RowNumber, int ColumnNumber, int ExtraTimeMinutes, string? AccommodationNotes);
public sealed record BulkScheduleInvigilatorResponseModel(Guid LecturerId, string LecturerName, bool IsChief);
public sealed record BulkScheduleRoomPlanResponseModel(Guid RoomId, string RoomCode, string RoomName, int Capacity,
    List<BulkScheduleStudentResponseModel> Students, List<BulkScheduleInvigilatorResponseModel> Invigilators);
public sealed record BulkExamSchedulePlanResponseModel(Guid RequestId, bool IsValid, string? PlanHash,
    List<BulkScheduleRoomPlanResponseModel> Rooms, List<Guid> UnusedRoomIds, List<Guid> UnusedLecturerIds, List<BulkScheduleIssueResponseModel> Issues);
public sealed record BulkCreatedScheduleResponseModel(Guid RoomId, Guid ExamShiftId, Guid ExamScheduleId, int StudentCount, int InvigilatorCount);
public sealed record BulkExamScheduleCreatedResponseModel(Guid RequestId, string PlanHash, DateTimeOffset CreatedAt,
    List<BulkCreatedScheduleResponseModel> Schedules);
