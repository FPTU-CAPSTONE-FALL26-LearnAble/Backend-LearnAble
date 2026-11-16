using LearnAble.BE.Services.DTOs;
using LearnAble.BE.API.Models.ResponseModel;
namespace LearnAble.BE.API.Models.Mappings;

public static class ExamMonitoringMapper
{
    public static MonitoringHeartbeatResponseModel ToResponseModel(this MonitoringHeartbeatResult result)
    {
        return new(result.ServerTime, result.LastSeenAt, result.SequenceNumber);
    }

    public static ExamMonitoringResponseModel ToResponseModel(this ExamMonitoringDto result)
    {
        return new(result.ServerTime, result.Students.Select(row => new ExamMonitoringStudentResponseModel(
            row.EnrollmentId, row.StudentId, row.StudentCode, row.StudentName, row.SeatCode, row.AttendanceStatus,
            row.AttemptId, row.AttemptStatus, row.ConnectionStatus, row.LastSeenAt, row.CameraStatus, row.CameraReportedAt,
            row.LastVerifiedVideoAt, row.AnsweredQuestionCount, row.TotalQuestionCount)).ToList());
    }
}
