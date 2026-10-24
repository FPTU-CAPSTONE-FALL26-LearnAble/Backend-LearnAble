using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.ResponseModel;
public sealed record ExamEntryStatusResponseModel(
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
