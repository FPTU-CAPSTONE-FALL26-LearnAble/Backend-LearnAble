namespace LearnAble.BE.Repositories.Queries;

public sealed record ExamMonitoringRow(Guid EnrollmentId, Guid StudentId, string StudentCode, string StudentName,
    string? SeatCode, string AttendanceStatus, Guid? AttemptId, string AttemptStatus, DateTimeOffset? DeadlineAt,
    int TotalQuestionCount, DateTimeOffset? LastSeenAt, string? CameraStatus, DateTimeOffset? LastVerifiedVideoAt);
