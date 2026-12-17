using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Enums;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Execution;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Mappings;

namespace LearnAble.BE.Services.Implementations;
public sealed partial class ExamResultService : IExamResultService
{
    private readonly IExamResultRepository _repository;
    private readonly IExamGradingEngine _engine;
    private readonly IExamAttemptFinalizationService _finalizer;
    private readonly TimeProvider _time;
    private readonly IExamSnapshotReader? _snapshotReader;
    private readonly IExamObjectStorage? _imageStorage;
    private readonly IExamAttendanceFinalizationService? _attendanceFinalizer;
    private readonly Coding.CodingJobService? _coding;
    private readonly IResultReleaseRepository? _resultReleases;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters =
        {
            new JsonStringEnumConverter()
        }
    };
    public ExamResultService(
        IExamResultRepository repository,
        IExamGradingEngine engine,
        IExamAttemptFinalizationService finalizer,
        TimeProvider time,
        IExamSnapshotReader? snapshotReader = null,
        IExamAttendanceFinalizationService? attendanceFinalizer = null,
        IExamObjectStorage? imageStorage = null,
        Coding.CodingJobService? coding = null,
        IResultReleaseRepository? resultReleases = null
    )
    {
        _repository = repository;
        _engine = engine;
        _finalizer = finalizer;
        _time = time;
        _snapshotReader = snapshotReader;
        _imageStorage = imageStorage;
        _coding = coding;
        _resultReleases = resultReleases;
        _attendanceFinalizer = attendanceFinalizer;
    }

    private DateTimeOffset Now()
    {
        var now = _time.GetUtcNow();
        return now.AddTicks(-(now.Ticks % 10));
    }

    private static void Require(
        bool condition,
        string code,
        string message,
        ExamResultError error = ExamResultError.Conflict
    )
    {
        if (!condition)
        {
            throw new ExamResultException(error, code, message);
        }
    }

    private static T Found<T>(T? value)
        where T : class => value ?? throw new ExamResultException(ExamResultError.NotFound, "RESOURCE_NOT_FOUND", "Resource not found in this university.");
    private static void Revision(Guid expected, Guid actual) => Require(expected == actual, "RESULT_CHANGED", "Resource changed. Reload and retry.", ExamResultError.PreconditionFailed);
    private static void Page(int page, int size) => Require(page > 0 && page <= 100000 && size is> 0 and <= 100, "INVALID_PAGE", "Use page >= 1 and pageSize 1..100.", ExamResultError.InvalidRequest);
    private static string Digest(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
    private static string SourceDigest(GradingAttemptData data, ExamSchedule schedule)
    {
        var questions = string.Join("|", data.Questions.OrderBy(q => q.ExamQuestionId).Select(q => q.ExamQuestionId + q.ContentSnapshot + q.MaxScore.ToString(CultureInfo.InvariantCulture)));
        var answers = string.Join("|", data.Answers.OrderBy(a => a.ExamQuestionId).Select(a => a.ExamQuestionId + ":" + a.Revision.ToString(CultureInfo.InvariantCulture) + ":" + a.AnswerPayload));
        return Digest(data.Attempt.ReceiptJson + "|" + (data.Attempt.SnapshotScoringPolicy ?? schedule.ExamSubject.ScoringPolicy) + "|" + questions + "|" + answers);
    }

    private static T Read<T>(string text)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(text, Json) ?? throw new JsonException();
        }
        catch (JsonException)
        {
            throw new ExamResultException(ExamResultError.Conflict, "INVALID_GRADING_DATA", "Stored grading input is invalid.");
        }
    }

    private async Task Actor(Guid id, UserRole role, CancellationToken cancellationToken)
    {
        var user = await _repository.GetUserAsync(id, cancellationToken);
        Require(user is not null && user.Role.ToContract() == role && user.Status == LearnAble.BE.Repositories.Enums.UserStatus.Active, "FORBIDDEN", "An active account with the required role in this university is required.", ExamResultError.Forbidden);
    }

    private static void IntegrityCleared(ExamAttempt attempt)
    {
        Require(attempt.IntegrityReview?.Status != LearnAble.BE.Repositories.Enums.ExamIntegrityStatus.PendingReview,
            "INTEGRITY_REVIEW_PENDING", "Resolve integrity reports before grading this attempt.");
        Require(attempt.IntegrityReview?.Status != LearnAble.BE.Repositories.Enums.ExamIntegrityStatus.Invalidated,
            "ATTEMPT_INVALIDATED", "This attempt was invalidated and cannot be graded.");
    }

    private static void Mutable(ExamSchedule schedule)
    {
        Require(!schedule.ResultsReleasedAt.HasValue, "RESULTS_RELEASED", "Released results are immutable.");
        Require(schedule.Status != LearnAble.BE.Repositories.Enums.ExamScheduleStatus.Cancelled, "SCHEDULE_CANCELLED", "The schedule is cancelled.");
    }

    private void Audit(
        ExamSchedule schedule,
        Guid actor,
        string action,
        Guid entityId,
        object changes
    )
    {
        _repository.AddAudit(new AuditLog { ActorId = actor, Action = action, EntityType = action switch
        {
            "AutoGradeExamSchedule" or "ReleaseExamScheduleResults" or "BulkAssignEssayGrader" => "ExamSchedule",
            "AssignEssayGrader" => "ExamGradingAssignment",
            "GradeEssay" => "ExamQuestionResult",
            _ => "ExamResult"
        }, EntityId = entityId, OccurredAt = Now(), Changes = JsonSerializer.Serialize(new { universityId = schedule.ExamSubject.Subject.UniversityId, examScheduleId = schedule.ExamScheduleId, changes }, Json) });
    }

    private static void Recalculate(ExamResult result)
    {
        InvalidateMarking(result);
        result.ReviewedAt = null;
        result.ReviewedBy = null;
        result.ReviewNote = null;
        result.AutoScore = result.Questions.Where(q => q.GradingMethod == LearnAble.BE.Repositories.Enums.ExamGradingMethod.Automatic).Sum(q => q.Score ?? 0);
        var manual = result.Questions.Where(q => q.GradingMethod == LearnAble.BE.Repositories.Enums.ExamGradingMethod.Manual).ToList();
        var complete = result.Questions.All(q => q.Score.HasValue);
        result.ManualScore = complete ? manual.Sum(q => q.Score ?? 0) : null;
        result.TotalScore = complete ? result.AutoScore + result.ManualScore : null;
        result.MaxScore = result.Questions.Sum(q => q.MaxScore);
        result.GradingStatus = complete ? LearnAble.BE.Repositories.Enums.ExamGradingStatus.Complete : LearnAble.BE.Repositories.Enums.ExamGradingStatus.NeedsManual;
        result.Revision = Guid.NewGuid();
    }

    private static GradingAssignmentDto Assignment(Guid attemptId, ExamGradingAssignment? assignment) => new(
            attemptId,
            assignment?.Revision ?? Guid.Empty,
            assignment?.LecturerId,
            assignment?.AssignedBy,
            assignment?.AssignedAt,
            assignment?.AssignmentNote
        );
    private static AssignedGradingAttemptDto AssignedAttempt(GradingAssignmentOverview item)
    {
        var assignment = item.Assignment;
        return new(
            assignment.AttemptId,
            assignment.Revision,
            assignment.LecturerId,
            assignment.AssignedBy,
            assignment.AssignedAt,
            assignment.AssignmentNote,
            item.Result?.GradingStatus.ToContract() ?? ExamGradingStatus.Pending,
            item.Result?.MarkingCompletedAt,
            item.Result?.MarkingCompletedBy
        );
    }

    private static void InvalidateMarking(ExamResult result)
    {
        result.MarkingCompletedAt = null;
        result.MarkingCompletedBy = null;
        result.ReviewedAt = null;
        result.ReviewedBy = null;
        result.ReviewNote = null;
    }

    private static bool RequiresMarking(GradingAttemptData data) => data.Questions.Any(question => question.QuestionType == LearnAble.BE.Repositories.Enums.QuestionType.Essay);
    private static bool MarkingConfirmed(GradingAttemptData data) => !RequiresMarking(data) || (data.Result?.MarkingCompletedAt is not null && data.Assignment is not null && data.Result.MarkingCompletedBy == data.Assignment.LecturerId);
    private static async Task<T> Run<T>(Func<Task<T>> action)
    {
        T value = default !;
        await ServiceExceptionBoundary.ExecuteAsync(async () =>
        {
            value = await action();
        });
        return value;
    }
}
