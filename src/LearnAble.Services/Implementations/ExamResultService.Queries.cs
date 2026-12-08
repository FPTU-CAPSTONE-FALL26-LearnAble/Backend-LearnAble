using LearnAble.BE.Repositories.Queries;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Enums;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Mappings;

namespace LearnAble.BE.Services.Implementations;
public sealed partial class ExamResultService
{
    public Task<ExamGradebookDto> GetGradebookAsync(
        Guid scheduleId,
        Guid actorId,
        int page,
        int size,
        CancellationToken cancellationToken
    )
    {
        return Run(async () =>
        {
            Page(page, size);
            await Actor(actorId, UserRole.Examiner, cancellationToken);
            var schedule = Found(await _repository.GetScheduleAsync(scheduleId, cancellationToken));
            var data = await _repository.GetGradebookAsync(scheduleId, page, size, cancellationToken);
            var summary = await _repository.GetReadinessAsync(scheduleId, cancellationToken);
            var rows = data.Items.Select(row => MapGradebookItem(row, schedule)).ToList();
            var unreviewed = await _repository.GetUnreviewedCountAsync(scheduleId, cancellationToken);
            var unconfirmed = await _repository.GetUnconfirmedMarkingCountAsync(scheduleId, cancellationToken);
            var blockers = await ReleaseBlockersAsync(schedule, summary, unreviewed, unconfirmed, cancellationToken);
            // The combined UI action reviews attempts first, then reloads the revision and releases.
            var approvalBlockers = blockers.Where(reason => reason != "REVIEW_INCOMPLETE").ToList();
            return new ExamGradebookDto(scheduleId, schedule.ResultsRevision, summary.Registered, summary.Absent, summary.Active, summary.Submitted, summary.Ungraded, summary.NeedsManual, new PagedResult<ExamGradebookItemDto> { Items = rows, TotalCount = data.TotalCount, PageNumber = page, PageSize = size }, unreviewed, blockers.Count == 0 && !schedule.ResultsReleasedAt.HasValue, blockers, schedule.ResultsReleasedAt, schedule.ResultsReleasedBy, unconfirmed, summary.PendingIntegrityReviews, summary.Invalidated,
                approvalBlockers.Count == 0 && !schedule.ResultsReleasedAt.HasValue, approvalBlockers);
        });
    }

    private static ExamGradebookItemDto MapGradebookItem(
        ExamGradebookRow row,
        LearnAble.BE.Repositories.Entities.ExamSchedule schedule)
    {
        var participation = ParticipationStatus(row, schedule);
        var policyZero = schedule.ResultsReleasedAt.HasValue && !row.AttemptId.HasValue &&
            participation is ("Absent" or "NotStarted");
        return new ExamGradebookItemDto(
            row.EnrollmentId,
            row.StudentId,
            row.UserCode,
            row.FullName,
            row.AttemptId,
            row.AttemptStatus?.ToContract(),
            row.AutoScore,
            row.ManualScore,
            policyZero ? 0m : row.TotalScore,
            row.MaxScore,
            row.GradingStatus?.ToContract(),
            row.LecturerId,
            row.ReviewedAt,
            row.ReviewedBy,
            row.RequiresMarkingConfirmation,
            row.MarkingCompletedAt,
            row.MarkingCompletedBy,
            row.AttendanceStatus?.ToContract(),
            participation,
            ParticipationLabel(row, schedule),
            row.IntegrityStatus?.ToString() ?? "None"
        );
    }

    private static string ParticipationStatus(ExamGradebookRow row, LearnAble.BE.Repositories.Entities.ExamSchedule schedule)
    {
        if (row.IntegrityStatus == LearnAble.BE.Repositories.Enums.ExamIntegrityStatus.Invalidated)
        {
            return "Invalidated";
        }
        if (row.AttendanceStatus == LearnAble.BE.Repositories.Enums.ExamAttendanceStatus.Absent)
        {
            return "Absent";
        }

        if (row.AttemptId.HasValue)
        {
            return row.AttemptStatus?.ToString() ?? "Unknown";
        }

        if (schedule.AttendancePolicyVersion == 0)
        {
            return "Absent";
        }

        if (row.AttendanceStatus is LearnAble.BE.Repositories.Enums.ExamAttendanceStatus.Present or
            LearnAble.BE.Repositories.Enums.ExamAttendanceStatus.CheckedOut)
        {
            return "NotStarted";
        }

        return "NotCheckedIn";
    }

    private static string ParticipationLabel(ExamGradebookRow row, LearnAble.BE.Repositories.Entities.ExamSchedule schedule)
    {
        return ParticipationStatus(row, schedule) switch
        {
            "Absent" => "Vắng",
            "NotStarted" => "Chưa làm bài",
            "NotCheckedIn" => "Chưa check-in",
            "Active" => "Đang thi",
            "Submitted" => "Đã nộp bài",
            "Cancelled" => "Đã hủy",
            "Invalidated" => "Bài thi bị hủy",
            _ => "Chưa xác định"
        };
    }

    public Task<ExamGradingDetailDto> GetDetailAsync(
        Guid attemptId,
        Guid actorId,
        bool lecturer,
        CancellationToken cancellationToken
    )
    {
        return Run(async () =>
        {
            await Actor(actorId, lecturer ? UserRole.Lecturer : UserRole.Examiner, cancellationToken);
            var data = Found(await _repository.GetDetailAsync(attemptId, cancellationToken));
            if (lecturer)
            {
                var assignment = await _repository.GetAssignmentAsync(attemptId, cancellationToken);
                Require(assignment?.LecturerId == actorId, "NOT_ASSIGNED", "You are not assigned to this attempt.", ExamResultError.Forbidden);
            }

            return await Detail(data, lecturer, cancellationToken);
        });
    }

    private async Task<ExamGradingDetailDto> Detail(GradingAttemptData data, bool essayOnly, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var rows = new List<ExamQuestionGradeDto>();
        foreach (var question in data.Questions.Where(q => !essayOnly || q.QuestionType == LearnAble.BE.Repositories.Enums.QuestionType.Essay))
        {
            var frozen = _snapshotReader is null ? Read<FrozenQuestion>(question.ContentSnapshot) : await _snapshotReader.ReadQuestionAsync(question.ContentSnapshot, question.ExamQuestionId, cancellationToken);
            var answer = data.Answers.SingleOrDefault(a => a.ExamQuestionId == question.ExamQuestionId);
            var payload = answer is null ? null : Read<AnswerPayloadDto>(answer.AnswerPayload);
            var grade = data.Result?.Questions.SingleOrDefault(q => q.ExamQuestionId == question.ExamQuestionId);
            var images = new List<ExamImageView>();
            foreach (var image in (frozen.Images ?? Array.Empty<ExamImage>()).OrderBy(image => image.DisplayOrder))
            {
                var expiresAt = Now().AddMinutes(10);
                string url;
                if (image.Asset.StorageVersionId is not null && _snapshotReader is not null)
                {
                    url = await _snapshotReader.AssetUrlAsync(image.Asset, expiresAt, cancellationToken);
                }
                else
                {
                    Require(_imageStorage is not null, "IMAGE_STORAGE_UNAVAILABLE", "Snapshot image storage is unavailable.");
                    url = await _imageStorage!.GetReadUrlAsync(image.Asset.Bucket, image.Asset.ObjectKey, expiresAt, cancellationToken);
                }
                images.Add(new(image.ImageId, image.Description, image.DisplayOrder, image.Width, image.Height, image.Asset.ContentType, url, expiresAt));
            }
            rows.Add(new ExamQuestionGradeDto(question.ExamQuestionId, question.Position, question.QuestionType.ToContract(), frozen.Content, payload?.Text, frozen.ReferenceAnswer, frozen.GradingCriteria, question.MaxScore, grade?.Score, grade?.GradingMethod.ToContract() ?? (question.QuestionType == LearnAble.BE.Repositories.Enums.QuestionType.Essay ? ExamGradingMethod.Manual : ExamGradingMethod.Automatic), grade?.GradedBy, grade?.GradedAt, grade?.Feedback, frozen.Options.Select(o => new ExamGradingOptionDto(o.OptionId, o.OriginalDisplayOrder, o.Content, o.IsCorrect)).ToList(), payload?.SelectedOptionIds ?? Array.Empty<Guid>(), images, LearnAble.BE.Services.Questions.EssayAnswerFormats.Effective(frozen.QuestionType, frozen.AnswerFormat)));
        }

        var result = data.Result;
        return new ExamGradingDetailDto(data.Attempt.AttemptId, data.Attempt.Enrollment.ExamScheduleId, data.Attempt.Enrollment.StudentId, data.Attempt.Enrollment.Student.AppUser.FullName, data.Attempt.Status.ToContract(), result?.GradingStatus.ToContract() ?? ExamGradingStatus.Pending, result?.AutoScore, result?.ManualScore, result?.TotalScore, result?.MaxScore ?? data.Questions.Sum(q => q.MaxScore), result?.Revision ?? Guid.Empty, rows, result?.ReviewedAt, result?.ReviewedBy, result?.ReviewNote, RequiresMarking(data), result?.MarkingCompletedAt, result?.MarkingCompletedBy, data.Attempt.IntegrityReview?.Status.ToString() ?? "None",
            await Exams.ExamScenarioPlayback.ReadAttemptAsync(data.Attempt.ScenarioSnapshot, data.Attempt.PaperVersionId, _snapshotReader, async audio =>
            {
                var expires = Now().AddMinutes(10);
                var url = audio.StorageVersionId is not null && _snapshotReader is not null
                    ? await _snapshotReader.AudioUrlAsync(audio, expires, cancellationToken)
                    : _imageStorage is not null ? await _imageStorage.GetReadUrlAsync(audio.Bucket, audio.ObjectKey, expires, cancellationToken) : null;
                return url is null ? null : new AttemptPlaybackDto(url, expires);
            }, cancellationToken));
    }
}
