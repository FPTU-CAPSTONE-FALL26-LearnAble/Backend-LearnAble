using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.Services.DTOs;

public sealed record ExtendExamTimeRequest(Guid OperationId, int AdditionalMinutes, string Reason);
public sealed record ExamTimeExtensionStateDto(Guid AttemptId, Guid EnrollmentId, Guid ScheduleId, Guid StudentId,
    ExamAttemptStatus Status, DateTimeOffset StartedAt, DateTimeOffset DeadlineAt, DateTimeOffset ShiftEndsAt,
    int ExtraTimeMinutes, int EnrollmentExtraTimeMinutes, DateTimeOffset ServerNow, long RemainingSeconds,
    bool CanExtend, int MaxAdditionalMinutes, Guid Revision);
public sealed record ExamTimeExtensionOperationDto(Guid OperationId, Guid AttemptId, int AdditionalMinutes,
    DateTimeOffset PreviousDeadlineAt, DateTimeOffset DeadlineAt, int TotalExtraTimeMinutes,
    DateTimeOffset ExtendedAt, Guid ExtendedBy, string Reason);
public sealed record ExamTimeExtensionResultDto(ExamTimeExtensionOperationDto Operation, ExamTimeExtensionStateDto Current);
