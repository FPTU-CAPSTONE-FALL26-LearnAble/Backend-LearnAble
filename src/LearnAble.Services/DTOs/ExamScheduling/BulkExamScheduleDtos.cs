namespace LearnAble.BE.Services.DTOs;

public sealed record BulkExamScheduleRequest(Guid RequestId, Guid ExamSubjectId, string Name,
    DateTimeOffset StartsAt, DateTimeOffset EndsAt, DateTimeOffset EntryOpensAt, DateTimeOffset EntryClosesAt,
    List<Guid> RoomIds, List<ExamEnrollmentSelection> Students, List<Guid> LecturerIds, int InvigilatorsPerRoom, Guid? InvigilationSlotId = null);
public sealed record BulkScheduleIssueDto(string Code, string ResourceType, Guid? ResourceId, Guid? ConflictingScheduleId, string Message);
public sealed record BulkScheduleSeatDto(Guid SeatId, string SeatCode, int RowNumber, int ColumnNumber, bool IsAvailable, bool HasComputer, bool HasCamera);
public sealed record BulkScheduleRoomInputDto(Guid RoomId, string RoomCode, string RoomName, bool IsActive, List<BulkScheduleSeatDto> Seats);
public sealed record BulkSchedulePersonDto(Guid UserId, string Name, bool IsEligible);
public sealed record BulkAllocationInputDto(string ExamName, bool IsArchived, int DurationMinutes,
    DateOnly SemesterStart, DateOnly SemesterEnd, bool RequiresCameraSeat,
    List<BulkScheduleRoomInputDto> Rooms, List<BulkSchedulePersonDto> Students, List<BulkSchedulePersonDto> Lecturers,
    List<BulkScheduleIssueDto> Conflicts);
public sealed record BulkScheduleStudentDto(Guid StudentId, string StudentName, Guid SeatId, string SeatCode,
    int RowNumber, int ColumnNumber, int ExtraTimeMinutes, string? AccommodationNotes);
public sealed record BulkScheduleInvigilatorDto(Guid LecturerId, string LecturerName, bool IsChief);
public sealed record BulkScheduleRoomPlanDto(Guid RoomId, string RoomCode, string RoomName, int Capacity,
    List<BulkScheduleStudentDto> Students, List<BulkScheduleInvigilatorDto> Invigilators);
public sealed record BulkExamSchedulePlanDto(Guid RequestId, bool IsValid, string? PlanHash,
    List<BulkScheduleRoomPlanDto> Rooms, List<Guid> UnusedRoomIds, List<Guid> UnusedLecturerIds, List<BulkScheduleIssueDto> Issues);
public sealed record BulkCreatedScheduleDto(Guid RoomId, Guid ExamShiftId, Guid ExamScheduleId, int StudentCount, int InvigilatorCount);
public sealed record BulkExamScheduleCreatedDto(Guid RequestId, string PlanHash, DateTimeOffset CreatedAt,
    List<BulkCreatedScheduleDto> Schedules);
