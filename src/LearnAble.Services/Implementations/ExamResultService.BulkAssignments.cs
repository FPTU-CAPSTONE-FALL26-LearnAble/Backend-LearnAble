using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Enums;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.Services.Implementations;

public sealed partial class ExamResultService
{
    public Task<BulkGradingAssignmentDto> AssignScheduleAsync(Guid scheduleId, Guid actorId, Guid expectedRevision,
        BulkAssignExamGraderRequest request, CancellationToken ct)
    {
        return Run(async () =>
        {
            await Actor(actorId, UserRole.Examiner, ct);
            Found(await _repository.GetScheduleAsync(scheduleId, ct));
            await using var transaction = await _repository.BeginWriteAsync(scheduleId, ct);
            var schedule = Found(await _repository.GetScheduleAsync(scheduleId, ct));
            Mutable(schedule);
            Revision(expectedRevision, schedule.ResultsRevision);
            await Actor(request.LecturerId, UserRole.Lecturer, ct);
            Require(await _repository.HasLecturerProfileAsync(request.LecturerId, ct), "LECTURER_PROFILE_REQUIRED", "The grader must have a lecturer profile.");
            Require(request.Note is null || request.Note.Length <= 4000, "INVALID_NOTE", "Assignment note cannot exceed 4000 characters.", ExamResultError.InvalidRequest);

            var targets = await _repository.GetAssignmentTargetsAsync(scheduleId, ct);
            var changes = targets.Where(target => target.Assignment is null ||
                (request.OverwriteExisting && target.Assignment.LecturerId != request.LecturerId)).ToList();
            var reassigned = changes.Count(target => target.Assignment is not null);
            // Validate the whole batch before touching any tracked assignment or review.
            Require(reassigned == 0 || !string.IsNullOrWhiteSpace(request.Note), "REASSIGNMENT_REASON_REQUIRED",
                "Provide a reason when changing existing graders.", ExamResultError.InvalidRequest);
            var reviewReset = changes.Count(target => target.Result?.ReviewedAt is not null);
            foreach (var target in changes)
            {
                ApplyAssignment(schedule, target.AttemptId, target.Assignment, target.Result, actorId, request.LecturerId, request.Note);
            }
            if (changes.Count > 0)
            {
                _repository.TouchSchedule(schedule);
                Audit(schedule, actorId, "BulkAssignEssayGrader", scheduleId, new
                {
                    lecturerId = request.LecturerId, overwriteExisting = request.OverwriteExisting, note = request.Note,
                    eligible = targets.Count, assigned = changes.Count - reassigned, reassigned,
                    unchanged = targets.Count - changes.Count, reviewReset
                });
                await _repository.SaveAsync(ct);
            }
            if (transaction is not null)
            {
                await transaction.CommitAsync(ct);
            }
            return new BulkGradingAssignmentDto(scheduleId, schedule.ResultsRevision, request.LecturerId,
                targets.Count, changes.Count - reassigned, reassigned, targets.Count - changes.Count, reviewReset);
        });
    }
}
