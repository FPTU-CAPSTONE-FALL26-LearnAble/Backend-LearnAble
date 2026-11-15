using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Enums;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.Services.Implementations;

public sealed partial class ExamResultService
{
    public Task<GradingAssignmentDto> GetAssignmentAsync(Guid attemptId, Guid actorId, CancellationToken ct)
    {
        return Run(async () =>
        {
            await Actor(actorId, UserRole.Examiner, ct);
            Found(await _repository.GetAttemptAsync(attemptId, ct));
            return Assignment(attemptId, await _repository.GetAssignmentAsync(attemptId, ct));
        });
    }

    public Task<GradingAssignmentDto> AssignAsync(Guid attemptId, Guid actorId, Guid expectedRevision, AssignExamGraderRequest request, CancellationToken ct)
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
            Require(data.Attempt.Status == LearnAble.BE.Repositories.Enums.ExamAttemptStatus.Submitted && data.Questions.Any(q => q.QuestionType == LearnAble.BE.Repositories.Enums.QuestionType.Essay),
                "NO_SUBMITTED_ESSAY", "Only submitted attempts containing Essay questions can be assigned.");
            await Actor(request.LecturerId, UserRole.Lecturer, ct);
            Require(await _repository.HasLecturerProfileAsync(request.LecturerId, ct), "LECTURER_PROFILE_REQUIRED", "The grader must have a lecturer profile.");
            Require(request.Note is null || request.Note.Length <= 4000, "INVALID_NOTE", "Assignment note cannot exceed 4000 characters.", ExamResultError.InvalidRequest);
            var assignment = await _repository.GetAssignmentAsync(attemptId, ct);
            Revision(expectedRevision, assignment?.Revision ?? Guid.Empty);
            if (assignment?.LecturerId == request.LecturerId)
            {
                return Assignment(attemptId, assignment);
            }
            assignment = ApplyAssignment(schedule, attemptId, assignment, data.Result, actorId, request.LecturerId, request.Note);
            _repository.TouchSchedule(schedule);
            await _repository.SaveAsync(ct);
            if (transaction is not null)
            {
                await transaction.CommitAsync(ct);
            }
            return Assignment(attemptId, assignment);
        });
    }

    public Task<PagedResult<AssignedGradingAttemptDto>> GetAssignmentsAsync(Guid? scheduleId, Guid actorId, bool lecturer, int page, int size, CancellationToken ct)
    {
        return Run(async () =>
        {
            Page(page, size);
            await Actor(actorId, lecturer ? UserRole.Lecturer : UserRole.Examiner, ct);
            if (scheduleId.HasValue)
            {
                Found(await _repository.GetScheduleAsync(scheduleId.Value, ct));
            }
            var data = await _repository.GetAssignmentsAsync(scheduleId, lecturer ? actorId : null, page, size, ct);
            return new PagedResult<AssignedGradingAttemptDto>
            {
                Items = data.Items.Select(AssignedAttempt).ToList(), TotalCount = data.TotalCount, PageNumber = page, PageSize = size
            };
        });
    }
    private ExamGradingAssignment ApplyAssignment(ExamSchedule schedule, Guid attemptId, ExamGradingAssignment? assignment,
        ExamResult? result, Guid actorId, Guid lecturerId, string? note)
    {
        var previous = assignment?.LecturerId;
        Require(assignment is null || !string.IsNullOrWhiteSpace(note), "REASSIGNMENT_REASON_REQUIRED",
            "Provide a reason when changing the grader.", ExamResultError.InvalidRequest);
        if (assignment is null)
        {
            assignment = new ExamGradingAssignment { AttemptId = attemptId };
            _repository.AddAssignment(assignment);
        }
        if (result is not null)
        {
            InvalidateMarking(result);
            result.ReviewedAt = null;
            result.ReviewedBy = null;
            result.ReviewNote = null;
            result.Revision = Guid.NewGuid();
        }
        assignment.LecturerId = lecturerId;
        assignment.AssignedBy = actorId;
        assignment.AssignedAt = Now();
        assignment.AssignmentNote = note;
        assignment.Revision = Guid.NewGuid();
        Audit(schedule, actorId, "AssignEssayGrader", attemptId, new { previous, lecturerId, note });
        return assignment;
    }

}
