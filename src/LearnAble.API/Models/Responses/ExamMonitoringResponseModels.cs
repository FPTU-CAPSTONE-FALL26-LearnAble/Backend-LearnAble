namespace LearnAble.BE.API.Models.ResponseModel;

public sealed record MonitoringHeartbeatResponseModel(DateTimeOffset ServerTime, DateTimeOffset LastSeenAt, long SequenceNumber);
public sealed record ExamMonitoringStudentResponseModel(Guid EnrollmentId, Guid StudentId, string StudentCode, string StudentName,
    string? SeatCode, string AttendanceStatus, Guid? AttemptId, string AttemptStatus, string ConnectionStatus,
    DateTimeOffset? LastSeenAt, string CameraStatus, DateTimeOffset? CameraReportedAt, DateTimeOffset? LastVerifiedVideoAt,
    int AnsweredQuestionCount, int TotalQuestionCount);
public sealed record ExamMonitoringResponseModel(DateTimeOffset ServerTime, IReadOnlyList<ExamMonitoringStudentResponseModel> Students);
