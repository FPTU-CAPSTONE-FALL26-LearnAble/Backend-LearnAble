using System.Data;
using System.Text.Json;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using Microsoft.EntityFrameworkCore;
namespace LearnAble.BE.Repositories.Implementations;

public sealed class ExamReportRepository(LearnAbleDbContext database) : IExamReportRepository
{
    public async Task<ExamReportData?> LoadAsync(Guid examSubjectId, Guid universityId, ExamReportScope scope,
        int maxEnrollments, int maxIncidents, CancellationToken token)
    {
        // All sheets and statistics for one request share the same read snapshot.
        await using var transaction = database.Database.IsRelational()
            ? await database.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, token) : null;
        var header = await database.ExamSubjects.AsNoTracking().Where(exam => exam.ExamSubjectId == examSubjectId && exam.Subject.UniversityId == universityId)
            .Select(exam => new ExamReportHeader(exam.ExamSubjectId, exam.Name, exam.Subject.SubjectNameEn, exam.Semester.SemesterName, exam.PassScore)).SingleOrDefaultAsync(token);
        if (header is null) { return null; }
        var schedules = database.ExamSchedules.AsNoTracking().Where(schedule => schedule.ExamSubjectId == examSubjectId &&
            schedule.ExamSubject.Subject.UniversityId == universityId && schedule.Status != ExamScheduleStatus.Cancelled);
        if (scope.ShiftId.HasValue) { schedules = schedules.Where(schedule => schedule.ExamShiftId == scope.ShiftId); }
        if (scope.RoomId.HasValue) { schedules = schedules.Where(schedule => (schedule.RoomId ?? schedule.ExamShift.ExamRoomId) == scope.RoomId); }
        var scheduleRows = await schedules.Select(schedule => new ExamReportSchedule(schedule.ExamScheduleId, schedule.ExamShiftId,
            schedule.ExamShift.Name, schedule.RoomId ?? schedule.ExamShift.ExamRoomId,
            schedule.Room == null ? schedule.ExamShift.ExamRoom.Name : schedule.Room.Name, schedule.ResultsReleasedAt)).ToListAsync(token);
        var enrollments = database.ExamEnrollments.AsNoTracking().Where(enrollment => enrollment.Status == ExamEnrollmentStatus.Registered &&
            schedules.Any(schedule => schedule.ExamScheduleId == enrollment.ExamScheduleId));
        if (!string.IsNullOrWhiteSpace(scope.StudentKeyword))
        {
            var keyword = scope.StudentKeyword.Trim().ToLowerInvariant();
            enrollments = enrollments.Where(enrollment => enrollment.Student.AppUser.UserCode.ToLower().Contains(keyword) || enrollment.Student.AppUser.FullName.ToLower().Contains(keyword));
        }
        if (scope.AttendanceStatus == "Unknown")
        {
            enrollments = enrollments.Where(enrollment => !database.StudentExamSheets.Any(sheet => sheet.EnrollmentId == enrollment.EnrollmentId));
        }
        else if (scope.AttendanceStatus is not null)
        {
            var attendance = Enum.Parse<ExamAttendanceStatus>(scope.AttendanceStatus);
            enrollments = enrollments.Where(enrollment => database.StudentExamSheets.Any(sheet => sheet.EnrollmentId == enrollment.EnrollmentId && sheet.AttendanceStatus == attendance));
        }
        if (scope.AttemptStatus == "NotStarted")
        {
            enrollments = enrollments.Where(enrollment => !database.ExamAttempts.Any(attempt => attempt.EnrollmentId == enrollment.EnrollmentId));
        }
        else if (scope.AttemptStatus is not null)
        {
            var status = Enum.Parse<ExamAttemptStatus>(scope.AttemptStatus);
            enrollments = enrollments.Where(enrollment => database.ExamAttempts.Any(attempt => attempt.EnrollmentId == enrollment.EnrollmentId && attempt.Status == status));
        }
        if (scope.GradingStatus == "NotGraded")
        {
            enrollments = enrollments.Where(enrollment => !database.ExamResults.Any(result => result.Attempt.EnrollmentId == enrollment.EnrollmentId));
        }
        else if (scope.GradingStatus is not null)
        {
            var status = Enum.Parse<ExamGradingStatus>(scope.GradingStatus);
            enrollments = enrollments.Where(enrollment => database.ExamResults.Any(result => result.Attempt.EnrollmentId == enrollment.EnrollmentId && result.GradingStatus == status));
        }
        if (scope.IntegrityStatus == "None")
        {
            enrollments = enrollments.Where(enrollment => !database.ExamAttempts.Any(attempt => attempt.EnrollmentId == enrollment.EnrollmentId && attempt.IntegrityReview != null));
        }
        else if (scope.IntegrityStatus is not null)
        {
            var status = Enum.Parse<ExamIntegrityStatus>(scope.IntegrityStatus);
            enrollments = enrollments.Where(enrollment => database.ExamAttempts.Any(attempt => attempt.EnrollmentId == enrollment.EnrollmentId && attempt.IntegrityReview != null && attempt.IntegrityReview.Status == status));
        }
        if (scope.Source is not null)
        {
            enrollments = enrollments.Where(enrollment => database.ExamAttemptIntegrityEvents.Any(entry => entry.EventType == ExamIntegrityEventType.Reported && entry.Source == scope.Source &&
                database.ExamAttempts.Any(attempt => attempt.AttemptId == entry.AttemptId && attempt.EnrollmentId == enrollment.EnrollmentId)));
        }
        if (await enrollments.CountAsync(token) > maxEnrollments) { throw new ExamReportLimitException(); }
        var students = await (from enrollment in enrollments
                              join attempt in database.ExamAttempts.AsNoTracking() on enrollment.EnrollmentId equals attempt.EnrollmentId into attempts
                              from attempt in attempts.DefaultIfEmpty()
                              join result in database.ExamResults.AsNoTracking() on (attempt == null ? (Guid?)null : attempt.AttemptId) equals (Guid?)result.AttemptId into results
                              from result in results.DefaultIfEmpty()
                              join sheet in database.StudentExamSheets.AsNoTracking() on enrollment.EnrollmentId equals sheet.EnrollmentId into sheets
                              from sheet in sheets.DefaultIfEmpty()
                              join assignment in database.ExamGradingAssignments.AsNoTracking() on (attempt == null ? (Guid?)null : attempt.AttemptId) equals (Guid?)assignment.AttemptId into assignments
                              from assignment in assignments.DefaultIfEmpty()
                              orderby enrollment.Student.AppUser.UserCode, enrollment.EnrollmentId
                              select new
                              {
                                  enrollment.EnrollmentId,
                                  enrollment.StudentId,
                                  enrollment.Student.AppUser.UserCode,
                                  enrollment.Student.AppUser.FullName,
                                  enrollment.ExamScheduleId,
                                  enrollment.ExamSchedule.ExamShiftId,
                                  ShiftName = enrollment.ExamSchedule.ExamShift.Name,
                                  RoomId = enrollment.ExamSchedule.RoomId ?? enrollment.ExamSchedule.ExamShift.ExamRoomId,
                                  RoomName = enrollment.ExamSchedule.Room == null ? enrollment.ExamSchedule.ExamShift.ExamRoom.Name : enrollment.ExamSchedule.Room.Name,
                                  Seat = sheet == null ? null : sheet.Seat.SeatCode,
                                  enrollment.ExamSchedule.AttendancePolicyVersion,
                                  Attendance = sheet == null ? (ExamAttendanceStatus?)null : sheet.AttendanceStatus,
                                  CheckIn = sheet == null ? null : sheet.CheckedInAt,
                                  CheckOut = sheet == null ? null : sheet.CheckedOutAt,
                                  AttemptId = attempt == null ? (Guid?)null : attempt.AttemptId,
                                  AttemptStatus = attempt == null ? (ExamAttemptStatus?)null : attempt.Status,
                                  StartedAt = attempt == null ? (DateTimeOffset?)null : attempt.StartedAt,
                                  SubmittedAt = attempt == null ? null : attempt.SubmittedAt,
                                  DeadlineAt = attempt == null ? (DateTimeOffset?)null : attempt.DeadlineAt,
                                  SubmissionReason = attempt == null ? null : attempt.SubmissionReason,
                                  Score = result == null ? null : result.TotalScore,
                                  MaxScore = result == null ? (decimal?)null : result.MaxScore,
                                  Grading = result == null ? (ExamGradingStatus?)null : result.GradingStatus,
                                  Reviewed = result == null ? null : result.ReviewedAt,
                                  HasEssay = attempt != null && database.AttemptQuestionSnapshots.Any(question => question.AttemptId == attempt.AttemptId && question.QuestionType == QuestionType.Essay),
                                  Marker = assignment == null ? (Guid?)null : assignment.LecturerId,
                                  MarkedBy = result == null ? null : result.MarkingCompletedBy,
                                  MarkedAt = result == null ? null : result.MarkingCompletedAt,
                                  Integrity = attempt == null || attempt.IntegrityReview == null ? (ExamIntegrityStatus?)null : attempt.IntegrityReview.Status,
                                  ResolvedBy = attempt == null || attempt.IntegrityReview == null ? null : attempt.IntegrityReview.ResolvedBy,
                                  ResolvedAt = attempt == null || attempt.IntegrityReview == null ? null : attempt.IntegrityReview.ResolvedAt,
                                  DecisionReason = attempt == null || attempt.IntegrityReview == null ? null : attempt.IntegrityReview.DecisionReason
                              }).ToListAsync(token);
        var studentRows = students.Select(row => new ExamReportStudentData(row.EnrollmentId, row.StudentId, row.UserCode, row.FullName,
            row.ExamScheduleId, row.ExamShiftId, row.ShiftName, row.RoomId, row.RoomName, row.Seat, row.AttendancePolicyVersion,
            row.Attendance?.ToString(), row.CheckIn, row.CheckOut, row.AttemptId, row.AttemptStatus?.ToString(), row.StartedAt,
            row.SubmittedAt, row.DeadlineAt, row.SubmissionReason?.ToString(), row.Score, row.MaxScore, row.Grading?.ToString(), row.Reviewed,
            row.HasEssay, row.Marker, row.MarkedBy, row.MarkedAt, row.Integrity?.ToString() ?? "None", row.ResolvedBy, row.ResolvedAt, row.DecisionReason)).ToList();
        var events = database.ExamAttemptIntegrityEvents.AsNoTracking().Where(entry => entry.EventType == ExamIntegrityEventType.Reported &&
            database.ExamAttempts.Any(attempt => attempt.AttemptId == entry.AttemptId && enrollments.Any(enrollment => enrollment.EnrollmentId == attempt.EnrollmentId)));
        if (scope.Source is not null) { events = events.Where(entry => entry.Source == scope.Source); }
        if (await events.CountAsync(token) > maxIncidents) { throw new ExamReportLimitException(); }
        var now = DateTimeOffset.UtcNow;
        var incidentRows = await (from entry in events
                                  join incident in database.Set<ExamAttemptSignalIncident>().AsNoTracking() on entry.EventId equals incident.IntegrityEventId into incidents
                                  from incident in incidents.DefaultIfEmpty()
                                  select new
                                  {
                                      entry.EventId,
                                      entry.AttemptId,
                                      entry.Source,
                                      Name = entry.Actor == null ? null : entry.Actor.FullName,
                                      Role = entry.Actor == null ? (UserRole?)null : entry.Actor.Role,
                                      entry.ReasonCode,
                                      entry.Reason,
                                      entry.ReportKind,
                                      entry.CreatedAt,
                                      entry.AttemptOffsetMs,
                                      LastSeen = incident == null ? (DateTimeOffset?)null : incident.LastSeenAt,
                                      Detected = incident == null ? (DateTimeOffset?)null : incident.DetectedAt,
                                      Recovered = incident == null ? null : incident.RecoveredAt,
                                      Ended = incident == null ? null : incident.EndedAt,
                                      HasVideo = database.Set<ProctoringRecordingSegment>().Any(segment => segment.Recording.AttemptId == entry.AttemptId &&
                                          segment.Status == ProctoringSegmentStatus.Ready && segment.DeletedAt == null && segment.Recording.DeletedAt == null && segment.Recording.ExpiresAt > now),
                                      HasRecording = database.Set<ProctoringRecording>().Any(recording => recording.AttemptId == entry.AttemptId),
                                      HasLogs = database.Set<ExamActivityLog>().Any(activity => activity.AttemptId == entry.AttemptId)
                                  }).ToListAsync(token);
        if (transaction is not null) { await transaction.CommitAsync(token); }
        return new(header, scheduleRows, studentRows, incidentRows.Select(row => new ExamReportIncidentData(row.EventId, row.AttemptId,
            row.Source, row.Name, row.Role?.ToString(), row.ReasonCode, row.Reason, row.ReportKind?.ToString(), row.CreatedAt,
            row.AttemptOffsetMs, row.LastSeen, row.Detected, row.Recovered, row.Ended,
            row.HasVideo ? "Available" : row.HasRecording ? "UnavailableOrNotReady" : "NoRecording", row.HasLogs)).ToList());
    }

    public async Task AuditExportAsync(Guid actorId, Guid universityId, Guid examSubjectId, string format, string filters,
        int enrollments, int incidents, DateTimeOffset generatedAt, CancellationToken token)
    {
        database.AuditLogs.Add(new AuditLog
        {
            ActorId = actorId,
            EntityType = "ExamReport",
            EntityId = examSubjectId,
            Action = "ExportExamReport",
            OccurredAt = generatedAt,
            Changes = JsonSerializer.Serialize(new { universityId, format, filters, enrollments, incidents })
        });
        await database.SaveChangesAsync(token);
    }
}
