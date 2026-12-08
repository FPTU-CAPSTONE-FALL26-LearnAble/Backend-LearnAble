using System.Security.Cryptography;
using System.Text;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;

namespace LearnAble.BE.Services.Implementations;

internal static class ProctoringFlagWriter
{
    public static async Task ReportAsync(IExamIntegrityRepository repository, Guid attemptId, string code,
        Guid operationId, long? offset, DateTimeOffset now, CancellationToken ct)
    {
        var attempt = await repository.GetAttemptAsync(attemptId, true, ct);
        if (attempt is null) return;
        var schedule = attempt.Enrollment.ExamSchedule;
        if (schedule.Status != ExamScheduleStatus.Open || !schedule.OpenedAt.HasValue ||
            schedule.ResultsReleasedAt.HasValue || attempt.IntegrityReview?.Status == ExamIntegrityStatus.Invalidated ||
            await repository.HasResultAsync(attemptId, ct) || await repository.GetOperationAsync(attemptId, operationId, ct) is not null)
            return;
        if (code == "CAMERA_UNAVAILABLE" && (!attempt.RecordingRequired ||
            attempt.RecordingCameraUnavailablePolicy != CameraUnavailablePolicy.AllowWithFlag)) return;
        var review = attempt.IntegrityReview;
        if (review is null)
        {
            review = new ExamAttemptIntegrityReview
            {
                AttemptId = attemptId, UniversityId = schedule.ExamSubject.Subject.UniversityId, CreatedAt = now
            };
            repository.AddReview(review);
        }
        review.Status = ExamIntegrityStatus.PendingReview;
        review.Revision = Guid.NewGuid();
        review.UpdatedAt = now;
        review.ResolvedAt = null;
        review.ResolvedBy = null;
        review.DecisionReason = null;
        repository.AddEvent(new ExamAttemptIntegrityEvent
        {
            AttemptId = attemptId, OperationId = operationId, Source = "System", ReasonCode = code,
            EventType = ExamIntegrityEventType.Reported,
            ReportKind = code == "CAMERA_UNAVAILABLE" ? ExamIntegrityReportKind.Observed : ExamIntegrityReportKind.Suspected,
            Reason = code == "CAMERA_UNAVAILABLE"
                ? "Camera unavailable during the exam (un-proctored); review the activity log before deciding."
                : "More than one person was seen in the camera frame; review the recording before deciding.",
            AttemptOffsetMs = offset, CreatedAt = now,
            RequestHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{attemptId}:{operationId}:{code}"))).ToLowerInvariant()
        });
        schedule.ResultsRevision = Guid.NewGuid();
    }
}
