using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Services.DTOs;
public sealed record ExamEntryStatusDto(
    Guid ExamScheduleId,
    Guid EnrollmentId,
    ExamEntryState State,
    bool CanEnterWaitingRoom,
    bool CanStartExam,
    ExamScheduleStatus ScheduleStatus,
    ExamAttendanceStatus AttendanceStatus,
    DateTimeOffset? OpenedAt,
    Guid? AttemptId,
    DateTimeOffset ServerTime,
    string MessageCode,
    string AnnouncementText
);
