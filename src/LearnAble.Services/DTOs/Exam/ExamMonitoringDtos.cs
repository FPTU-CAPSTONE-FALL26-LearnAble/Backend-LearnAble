namespace LearnAble.BE.Services.DTOs;

public sealed record MonitoringHeartbeat(Guid ClientSessionId, long SequenceNumber, string CameraStatus);
public sealed record MonitoringHeartbeatResult(DateTimeOffset ServerTime, DateTimeOffset LastSeenAt, long SequenceNumber);
public sealed record ExamMonitoringStudent(Guid EnrollmentId, Guid StudentId, string StudentCode, string StudentName,
    string? SeatCode, string AttendanceStatus, Guid? AttemptId, string AttemptStatus, string ConnectionStatus,
    DateTimeOffset? LastSeenAt, string CameraStatus, DateTimeOffset? CameraReportedAt, DateTimeOffset? LastVerifiedVideoAt,
    int AnsweredQuestionCount, int TotalQuestionCount);
public sealed record ExamMonitoringDto(DateTimeOffset ServerTime, IReadOnlyList<ExamMonitoringStudent> Students);
