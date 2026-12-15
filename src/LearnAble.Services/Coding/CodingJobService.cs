using System.Text.Json;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Services.Coding;

public sealed record CodingJobDto(Guid SubmissionId, string Status, IReadOnlyList<CodingPublicResult>? PublicResults = null);

public sealed record CodingOperatorJobDto(Guid SubmissionId, Guid QuestionId, string Status, string? ErrorCode, bool IsRun);

public sealed class CodingJobService(ICodingRepository repository, IUniversityAccessContext access, TimeProvider time,
    IOptions<Judge0Settings> settings, IOptions<CodingMessagingOptions>? messaging = null)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<CodingJobDto> EnqueueAsync(Guid universityId, Guid studentId, Guid attemptId, bool practice,
        Guid questionId, Guid operationId, bool run, AnswerPayloadDto? answer, long revision, long expectedRevision, bool active,
        CancellationToken token)
    {
        var jobs = await repository.ListAsync(attemptId, practice, questionId, token);
        var existing = jobs.SingleOrDefault(job => job.OperationId == operationId);
        if (existing is not null)
        {
            Require(existing.IsRun == run && existing.AnswerRevision == expectedRevision, "Operation ID was already used for a different request.");
            return StudentView(existing);
        }

        Require(active, "The attempt is no longer accepting code.");
        Require(settings.Value.Enabled, "Code execution is temporarily unavailable.");
        Require(operationId != Guid.Empty && revision > 0 && revision == expectedRevision && HasCode(answer), "Save a valid Coding answer before running or submitting.");
        var count = jobs.Count(job => job.IsRun == run);
        return StudentView(Add(universityId, studentId, attemptId, practice, questionId, operationId, run,
            answer!, revision, count + 1));
    }

    public async Task FinalizeAsync(Guid universityId, Guid studentId, Guid attemptId, bool practice, Guid questionId,
        AnswerPayloadDto? answer, long revision, CancellationToken token)
    {
        var jobs = await repository.ListAsync(attemptId, practice, questionId, token);
        var latest = jobs.FirstOrDefault(job => !job.IsRun);
        if (latest is not null)
        {
            var selected = await repository.FindAsync(latest.SubmissionId, token) ?? throw NotFound();
            selected.IsSelected = true;
            if (messaging?.Value.UsesRabbitMq == true && selected.Status == CodingJobStatus.Pending) repository.Schedule(selected);
        }
        else if (HasCode(answer))
        {
            var selected = Add(universityId, studentId, attemptId, practice, questionId, Guid.NewGuid(), false, answer!, revision, 1);
            selected.IsSelected = true;
            if (messaging?.Value.UsesRabbitMq == true) repository.Schedule(selected);
        }
    }

    // Call after the attempt has been finalized, so no new graded submission can supersede it.
    public async Task<decimal?> FinalScoreAsync(Guid attemptId, bool practice, Guid questionId, CancellationToken token)
    {
        var jobs = await repository.ListAsync(attemptId, practice, questionId, token);
        return FinalScore(jobs);
    }

    public static decimal? FinalScore(IEnumerable<CodingSubmission> jobs)
    {
        var latest = jobs.Where(job => !job.IsRun).MaxBy(job => job.Sequence);
        return latest is null ? 0m : latest.Status == CodingJobStatus.Completed ? latest.Score : null;
    }

    public async Task<CodingJobDto> StudentJobAsync(Guid id, CancellationToken token)
    {
        var job = await repository.FindAsync(id, token);
        if (job is null || access.Role != "Student" || access.UniversityId != job.UniversityId || access.UserId != job.StudentId)
        {
            throw NotFound();
        }

        return StudentView(job);
    }

    public async Task<IReadOnlyList<CodingJobDto>> StudentHistoryAsync(Guid attemptId, bool practice, Guid questionId,
        CancellationToken token, Guid? sessionId = null)
    {
        if (practice && await repository.PracticeSessionIdAsync(attemptId, token) != sessionId)
        {
            throw NotFound();
        }

        var jobs = await repository.ListAsync(attemptId, practice, questionId, token);
        return jobs.Where(job => !job.IsRun && job.UniversityId == access.UniversityId && job.StudentId == access.UserId)
            .Select(StudentView).ToList();
    }

    public async Task<IReadOnlyList<CodingOperatorJobDto>> OperatorJobsAsync(Guid attemptId, bool practice, CancellationToken token)
    {
        if (access.UserId is not Guid actor || access.Role != (practice ? "Lecturer" : "Examiner"))
        {
            throw NotFound();
        }

        var jobs = await repository.AttemptJobsAsync(attemptId, practice, token);
        if (jobs.Count == 0)
        {
            return [];
        }

        var authority = await repository.RetryAuthorityAsync(jobs[0], token);
        if (authority is null || (practice && authority.PracticeOwnerId != actor))
        {
            throw NotFound();
        }

        return jobs.Select(job => new CodingOperatorJobDto(job.SubmissionId, job.QuestionId, job.Status.ToString(),
            job.ErrorCode, job.IsRun)).ToList();
    }

    public async Task<CodingJobDto> RetryAsync(Guid id, CancellationToken token)
    {
        await using var transaction = await repository.BeginJobAsync(id, token);
        var job = await repository.FindAsync(id, token);
        if (job is null || access.UniversityId != job.UniversityId || access.UserId is not Guid actor)
        {
            throw NotFound();
        }

        var authority = await repository.RetryAuthorityAsync(job, token);
        var allowed = authority is not null && (job.PracticeAttemptId.HasValue
            ? access.Role == "Lecturer" && authority.PracticeOwnerId == actor
            : access.Role == "Examiner");
        if (!allowed)
        {
            throw NotFound();
        }

        Require(!authority!.ResultsReleased && job.Status == CodingJobStatus.InfrastructureFailed,
            "Only infrastructure failures can be retried before release.");
        // Resuming a known token is safe. An uncertain POST needs a new
        // execution row, preserving evidence that the original might have run.
        foreach (var execution in job.Executions.Where(row => row.Outcome is null))
        {
            if (execution.Token is null || job.ErrorCode == "PollExpired")
            {
                execution.Outcome = execution.Token is null ? "DispatchUncertain" : "PollExpired";
            }
            else
            {
                execution.TransientErrors = 0;
            }
        }

        var duplicatePossible = job.Executions.Any(row => row.Outcome is "DispatchUncertain" or "PollExpired");
        job.Status = CodingJobStatus.Pending;
        job.ErrorCode = null;
        job.QueueBackoffs = 0;
        job.NextRunAt = time.GetUtcNow();
        if (messaging?.Value.UsesRabbitMq == true) repository.Schedule(job);
        repository.Audit(new AuditLog
        {
            ActorId = actor,
            EntityId = job.SubmissionId,
            EntityType = "CodingSubmission",
            Action = "RetryCodingInfrastructureFailure",
            Changes = JsonSerializer.Serialize(new { universityId = job.UniversityId, duplicatePossible })
        });
        await repository.SaveAsync(token);
        if (transaction is not null)
        {
            await transaction.CommitAsync(token);
        }

        return new CodingJobDto(job.SubmissionId, job.Status.ToString());
    }

    private CodingSubmission Add(Guid universityId, Guid studentId, Guid attemptId, bool practice, Guid questionId,
        Guid operationId, bool run, AnswerPayloadDto answer, long revision, int sequence)
    {
        var now = time.GetUtcNow();
        var job = new CodingSubmission
        {
            UniversityId = universityId,
            StudentId = studentId,
            ExamAttemptId = practice ? null : attemptId,
            PracticeAttemptId = practice ? attemptId : null,
            QuestionId = questionId,
            OperationId = operationId,
            AnswerRevision = revision,
            Sequence = sequence,
            IsRun = run,
            SourceCode = answer.SourceCode!,
            LanguageCode = answer.LanguageCode!,
            CreatedAt = now,
            NextRunAt = now,
            Status = CodingJobStatus.Pending
        };
        repository.Add(job);
        if (run && messaging?.Value.UsesRabbitMq == true) repository.Schedule(job);
        return job;
    }

    private static CodingJobDto StudentView(CodingSubmission job)
    {
        // No hidden case progress, timing, verdict, score or infrastructure
        // state may be inferred by polling. Grades use existing release APIs.
        if (!job.IsRun)
        {
            return new CodingJobDto(job.SubmissionId, "Submitted");
        }

        var output = job.Status == CodingJobStatus.Completed && job.PublicResultJson is not null
            ? JsonSerializer.Deserialize<List<CodingPublicResult>>(job.PublicResultJson, Json)
            : null;
        return new CodingJobDto(job.SubmissionId, job.Status.ToString(), output);
    }

    private static bool HasCode(AnswerPayloadDto? answer) =>
        answer is { Kind: Enums.QuestionType.Coding, SourceCode: { } source } && !string.IsNullOrWhiteSpace(source) &&
        CodingQuestionRules.IsValidSource(answer.LanguageCode, source);

    private static ExamAuthoringException NotFound() => new(ExamError.NotFound, "Coding submission not found.");
    private static void Require(bool valid, string message)
    {
        if (!valid)
        {
            throw new ExamAuthoringException(ExamError.Conflict, message);
        }
    }
}
