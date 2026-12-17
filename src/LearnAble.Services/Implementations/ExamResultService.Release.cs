using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Queries;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Enums;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.Services.Implementations;

public sealed partial class ExamResultService
{
    private async Task<List<string>> ReleaseBlockersAsync(ExamSchedule schedule, ExamResultReadiness counts, int unreviewed, int unconfirmed, CancellationToken ct)
    {
        var blockers = new List<string>();
        if (schedule.Status is not (LearnAble.BE.Repositories.Enums.ExamScheduleStatus.Open or LearnAble.BE.Repositories.Enums.ExamScheduleStatus.Closed) || !schedule.OpenedAt.HasValue)
        {
            blockers.Add("SCHEDULE_NOT_OPENED");
        }
        // Closing the last shared room completes the shift without changing its planned end.
        // A single closed room (or the first phase of examiner early-end) is insufficient.
        var ended = Now() >= schedule.ExamShift.EndsAt ||
            schedule.ExamShift.Status == LearnAble.BE.Repositories.Enums.ExamShiftStatus.Completed &&
            schedule.Status == LearnAble.BE.Repositories.Enums.ExamScheduleStatus.Closed && schedule.ClosedAt.HasValue &&
            !await _repository.HasUnclosedShiftSchedulesAsync(schedule.ExamShiftId, ct);
        if (!ended)
        {
            blockers.Add("SHIFT_NOT_ENDED");
        }
        if (counts.Registered == 0)
        {
            blockers.Add("NO_ENROLLMENTS");
        }
        if (schedule.AttendancePolicyVersion == 1 && (!schedule.AttendanceFinalizedAt.HasValue || counts.AttendancePending > 0))
        {
            blockers.Add("ATTENDANCE_INCOMPLETE");
        }
        if (counts.PendingIntegrityReviews > 0)
        {
            blockers.Add("INTEGRITY_REVIEW_PENDING");
        }
        if (counts.Active > 0)
        {
            blockers.Add("ACTIVE_ATTEMPTS_REMAIN");
        }
        if (counts.Ungraded > 0)
        {
            blockers.Add("UNGRADED_ATTEMPTS");
        }
        if (counts.NeedsManual > 0)
        {
            blockers.Add("MANUAL_GRADING_INCOMPLETE");
        }
        if (unconfirmed > 0)
        {
            blockers.Add("MARKING_CONFIRMATION_INCOMPLETE");
        }
        if (unreviewed > 0)
        {
            blockers.Add("REVIEW_INCOMPLETE");
        }
        return blockers;
    }

    public Task<ExamGradingDetailDto> ReviewAsync(Guid attemptId, Guid actorId, Guid expectedRevision, ReviewExamResultRequest request, CancellationToken ct)
    {
        return Run(async () =>
        {
            await Actor(actorId, UserRole.Examiner, ct);
            var initial = Found(await _repository.GetAttemptAsync(attemptId, ct));
            await using var transaction = await _repository.BeginWriteAsync(initial.Enrollment.ExamScheduleId, ct);
            var data = Found(await _repository.GetDetailAsync(attemptId, ct));
            var schedule = Found(await _repository.GetScheduleAsync(data.Attempt.Enrollment.ExamScheduleId, ct));
            Mutable(schedule);
            IntegrityCleared(data.Attempt);
            Require(data.Result is not null, "GRADING_NOT_INITIALIZED", "Run automatic grading before reviewing this attempt.");
            var result = Found(data.Result);
            Revision(expectedRevision, result.Revision);
            Require(request.Note is null || request.Note.Length <= 4000, "INVALID_NOTE", "Review note cannot exceed 4000 characters.", ExamResultError.InvalidRequest);
            Require(!request.Reviewed || (data.Attempt.Status == LearnAble.BE.Repositories.Enums.ExamAttemptStatus.Submitted &&
                result.GradingStatus == LearnAble.BE.Repositories.Enums.ExamGradingStatus.Complete && result.TotalScore.HasValue),
                "GRADING_INCOMPLETE", "Complete grading before confirming review.");
            Require(!request.Reviewed || MarkingConfirmed(data), "MARKING_NOT_CONFIRMED", "The assigned Lecturer must confirm marking completion before review.");
            Require(!request.Reviewed || result.SourceAnswerDigest == SourceDigest(data, schedule), "GRADING_INPUT_CHANGED", "Grading inputs changed. Regrade before review.");
            var alreadyReviewed = result.ReviewedAt.HasValue;
            if (alreadyReviewed != request.Reviewed || result.ReviewNote != request.Note)
            {
                Require(request.Reviewed || !alreadyReviewed || !string.IsNullOrWhiteSpace(request.Note), "REVIEW_REASON_REQUIRED", "Provide a reason when undoing review.", ExamResultError.InvalidRequest);
                result.ReviewedAt = request.Reviewed ? Now() : null;
                result.ReviewedBy = request.Reviewed ? actorId : null;
                result.ReviewNote = request.Note;
                result.Revision = Guid.NewGuid();
                _repository.TouchSchedule(schedule);
                Audit(schedule, actorId, request.Reviewed ? "ReviewExamResult" : "UndoExamResultReview", attemptId, new { request.Reviewed, request.Note });
                await _repository.SaveAsync(ct);
            }
            if (transaction is not null)
            {
                await transaction.CommitAsync(ct);
            }
            return await Detail(data, false, ct);
        });
    }

    public Task<ExamResultReleaseDto> ReleaseAsync(Guid scheduleId, Guid actorId, Guid expectedRevision, CancellationToken ct)
    {
        return Run(async () =>
        {
            await Actor(actorId, UserRole.Examiner, ct);
            var initialSchedule = Found(await _repository.GetScheduleAsync(scheduleId, ct));
            if (initialSchedule.AttendancePolicyVersion == 1)
            {
                Require(_attendanceFinalizer is not null, "ATTENDANCE_UNAVAILABLE", "Attendance maintenance is unavailable.");
                await _attendanceFinalizer!.FinalizeAsync(scheduleId, ct);
            }
            await using var transaction = await _repository.BeginWriteAsync(scheduleId, ct);
            var schedule = Found(await _repository.GetScheduleAsync(scheduleId, ct));
            var counts = await _repository.GetReadinessAsync(scheduleId, ct);
            if (schedule.ResultsReleasedAt.HasValue)
            {
                return new ExamResultReleaseDto(scheduleId, schedule.ResultsRevision, schedule.ResultsReleasedAt.Value, schedule.ResultsReleasedBy!.Value, counts.Submitted);
            }
            Revision(expectedRevision, schedule.ResultsRevision);
            var blockers = await ReleaseBlockersAsync(schedule, counts, await _repository.GetUnreviewedCountAsync(scheduleId, ct), await _repository.GetUnconfirmedMarkingCountAsync(scheduleId, ct), ct);
            Require(blockers.Count == 0, "RESULTS_NOT_READY", "Cannot release results: " + string.Join(", ", blockers));
            // Revalidate the complete persisted result set under the same lock as grade/review writes.
            foreach (var data in await _repository.GetSubmittedAsync(scheduleId, ct))
            {
                var result = Found(data.Result);
                Require(MarkingConfirmed(data) && result.ReviewedAt.HasValue && result.Questions.Count == data.Questions.Count && result.Questions.All(q => q.Score.HasValue) &&
                    result.TotalScore == result.Questions.Sum(q => q.Score ?? 0) && result.MaxScore == data.Questions.Sum(q => q.MaxScore) &&
                    result.SourceAnswerDigest == SourceDigest(data, schedule), "GRADING_INPUT_CHANGED", "A result is incomplete or changed after grading/review.");
            }
            schedule.ResultsReleasedAt = Now();
            schedule.ResultsReleasedBy = actorId;
            _repository.TouchSchedule(schedule);
            if (_resultReleases is not null) await _resultReleases.StageOfficialAsync(schedule, ct);
            Audit(schedule, actorId, "ReleaseExamScheduleResults", scheduleId,
                new { releasedAt = schedule.ResultsReleasedAt, releasedBy = actorId, submitted = counts.Submitted, absent = counts.Absent, revision = schedule.ResultsRevision });
            await _repository.SaveAsync(ct);
            if (transaction is not null)
            {
                await transaction.CommitAsync(ct);
            }
            return new ExamResultReleaseDto(scheduleId, schedule.ResultsRevision, schedule.ResultsReleasedAt.Value, actorId, counts.Submitted);
        });
    }

    public Task<StudentExamResultDto> GetStudentResultAsync(Guid scheduleId, Guid studentId, CancellationToken ct)
    {
        return Run(async () =>
        {
            await Actor(studentId, UserRole.Student, ct);
            var enrollment = Found(await _repository.GetOwnEnrollmentAsync(scheduleId, studentId, ct));
            var schedule = Found(await _repository.GetScheduleAsync(scheduleId, ct));
            Require(schedule.ResultsReleasedAt.HasValue, "RESULTS_NOT_RELEASED", "Results have not been released.", ExamResultError.Forbidden);
            // Only this student's enrollment is used; no client-supplied owner or unfiltered result query.
            var gradebook = await _repository.GetStudentAttemptAsync(enrollment.EnrollmentId, ct);
            if (gradebook?.IntegrityReview?.Status == LearnAble.BE.Repositories.Enums.ExamIntegrityStatus.Invalidated)
            {
                return new StudentExamResultDto(scheduleId, gradebook.AttemptId, "Invalidated", null, null, null, null,
                    schedule.ExamSubject.PassScore, null, schedule.ResultsReleasedAt.Value, schedule.ResultsReleasedBy!.Value);
            }
            if (gradebook is null || gradebook.Status == LearnAble.BE.Repositories.Enums.ExamAttemptStatus.Cancelled)
            {
                var participationStatus = "Cancelled";
                if (gradebook is null)
                {
                    var attendance = await _repository.GetAttendanceAsync(enrollment.EnrollmentId, ct);
                    participationStatus = schedule.AttendancePolicyVersion == 0 ||
                        attendance?.AttendanceStatus == LearnAble.BE.Repositories.Enums.ExamAttendanceStatus.Absent
                        ? "Absent"
                        : attendance?.AttendanceStatus is LearnAble.BE.Repositories.Enums.ExamAttendanceStatus.Present or
                            LearnAble.BE.Repositories.Enums.ExamAttendanceStatus.CheckedOut ? "NotStarted" : "NotCheckedIn";
                }
                var policyZero = gradebook is null && participationStatus is ("Absent" or "NotStarted");
                return new StudentExamResultDto(scheduleId, gradebook?.AttemptId, participationStatus, null, null,
                    policyZero ? 0m : null, null, schedule.ExamSubject.PassScore, policyZero ? false : null,
                    schedule.ResultsReleasedAt.Value, schedule.ResultsReleasedBy!.Value);
            }
            var result = Found(await _repository.GetResultAsync(gradebook.AttemptId, ct));
            Require(result.GradingStatus == LearnAble.BE.Repositories.Enums.ExamGradingStatus.Complete && result.TotalScore.HasValue,
                "RESULT_UNAVAILABLE", "The released result is unavailable.");
            return new StudentExamResultDto(scheduleId, gradebook.AttemptId, "Graded", result.AutoScore, result.ManualScore, result.TotalScore,
                result.MaxScore, schedule.ExamSubject.PassScore, result.TotalScore >= schedule.ExamSubject.PassScore,
                schedule.ResultsReleasedAt.Value, schedule.ResultsReleasedBy!.Value);
        });
    }
}
