using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.API.Models.ResponseModel;

public sealed record ExamTimeExtensionStateResponseModel(Guid AttemptId, Guid EnrollmentId, Guid ScheduleId, Guid StudentId,
    ExamAttemptStatus Status, DateTimeOffset StartedAt, DateTimeOffset DeadlineAt, DateTimeOffset ShiftEndsAt,
    int ExtraTimeMinutes, int EnrollmentExtraTimeMinutes, DateTimeOffset ServerNow, long RemainingSeconds,
    bool CanExtend, int MaxAdditionalMinutes, Guid Revision);
public sealed record ExamTimeExtensionOperationResponseModel(Guid OperationId, Guid AttemptId, int AdditionalMinutes,
    DateTimeOffset PreviousDeadlineAt, DateTimeOffset DeadlineAt, int TotalExtraTimeMinutes,
    DateTimeOffset ExtendedAt, Guid ExtendedBy, string Reason);
public sealed record ExamTimeExtensionResultResponseModel(ExamTimeExtensionOperationResponseModel Operation, ExamTimeExtensionStateResponseModel Current);
