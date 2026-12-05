using LearnAble.BE.Services.Questions;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exams;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Mappings;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Services.Implementations;
/// <summary>
/// Student attempt lifecycle: lazy start after opening, recovery, revisioned saves, atomic submit and
/// deadline finalization. Deadlines are enforced on every request, so no background worker is required for correctness.
/// </summary>
public sealed partial class ExamAttemptService : IExamAttemptService
{
    public const int MaxFinalAnswers = 100;
    public const int MaxOperationStatusIds = 100;
    public const int MaxEssayLength = 100_000;
    private static readonly TimeSpan PlaybackLifetime = TimeSpan.FromMinutes(10);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters =
        {
            new JsonStringEnumConverter()
        }
    };
    private readonly IExamAttemptRepository _attempts;
    private readonly IExamRoomOperationRepository _rooms;
    private readonly IExamObjectStorage _storage;
    private readonly TimeProvider _time;
    private readonly IExamResultRepository _results;
    private readonly IExamSnapshotReader? _snapshotReader;
    private readonly ProctoringSettings _proctoring;
    private readonly ExamActivitySettings _activities;
    private readonly Coding.CodingJobService? _coding;
    public ExamAttemptService(
        IExamAttemptRepository attempts,
        IExamRoomOperationRepository rooms,
        IExamObjectStorage storage,
        TimeProvider time,
        IExamResultRepository results,
        IExamSnapshotReader? snapshotReader = null,
        IOptions<ProctoringSettings>? proctoring = null,
        IOptions<ExamActivitySettings>? activities = null,
        Coding.CodingJobService? coding = null
    )
    {
        _attempts = attempts;
        _rooms = rooms;
        _storage = storage;
        _time = time;
        _results = results;
        _snapshotReader = snapshotReader;
        _proctoring = proctoring?.Value ?? new ProctoringSettings();
        _coding = coding;
        _activities = activities?.Value ?? new ExamActivitySettings();
    }

    // Tracks whether this write already finalized an attempt: that transition must commit even if the request is then rejected.
    private sealed class WriteScope
    {
        public bool MustCommit { get; set; }
    }

    private sealed class AttemptState
    {
        public required ExamAttempt Attempt { get; init; }
        public required Dictionary<Guid, AttemptQuestionSnapshot> Questions { get; init; }
        public required Dictionary<Guid, AttemptAnswer> Answers { get; init; }
    }

    // PostgreSQL timestamptz stores microseconds; truncate so acknowledgements round-trip exactly.
    private DateTimeOffset Now()
    {
        var now = _time.GetUtcNow();
        return now.AddTicks(-(now.Ticks % 10));
    }

    private static void Require(
        bool condition,
        ExamAttemptError error,
        string code,
        string message
    )
    {
        if (!condition)
        {
            throw new ExamAttemptException(error, code, message);
        }
    }

    private static ExamAttemptException NotFound(string message = "Exam attempt not found.")
    {
        return new ExamAttemptException(ExamAttemptError.NotFound, "RESOURCE_NOT_FOUND", message);
    }

    private static T Read<T>(string json)
    {
        return JsonSerializer.Deserialize<T>(json, Json) ?? throw new InvalidOperationException("Stored exam attempt data is invalid.");
    }

    private static string Write<T>(T value)
    {
        return JsonSerializer.Serialize(value, Json);
    }

    private async Task<T> CommitAsync<T>(IRepositoryTransaction? transaction, Func<WriteScope, Task<T>> action, CancellationToken cancellationToken)
    {
        var scope = new WriteScope();
        T result = default !;
        ExamAttemptException? rejection = null;
        try
        {
            result = await action(scope);
        }
        catch (ExamAttemptException exception)when (scope.MustCommit)
        {
            rejection = exception;
        }

        await _attempts.SaveChangesAsync(cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        if (rejection is not null)
        {
            throw rejection;
        }

        return result;
    }

    private async Task<ExamAttempt> GetOwnedAsync(Guid attemptId, Guid studentId, CancellationToken cancellationToken)
    {
        var attempt = await _attempts.GetAttemptAsync(attemptId, cancellationToken);
        // Another student's attempt is indistinguishable from a missing one.
        if (attempt is null || attempt.Enrollment.StudentId != studentId)
        {
            throw NotFound();
        }

        var user = attempt.Enrollment.Student.AppUser;
        Require(user.Role == UserRole.Student && user.Status == UserStatus.Active, ExamAttemptError.Forbidden, "FORBIDDEN", "An active student account is required.");
        return attempt;
    }

    private async Task<AttemptState> LoadStateAsync(ExamAttempt attempt, CancellationToken cancellationToken)
    {
        var questions = await _attempts.GetQuestionsAsync(attempt.AttemptId, cancellationToken);
        var answers = await _attempts.GetAnswersAsync(attempt.AttemptId, cancellationToken);
        return new AttemptState
        {
            Attempt = attempt,
            Questions = questions.ToDictionary(x => x.ExamQuestionId),
            Answers = answers.ToDictionary(x => x.ExamQuestionId)
        };
    }

    public async Task<ExamAttemptStartResult> StartAsync(Guid scheduleId, Guid studentId, CancellationToken cancellationToken)
    {
        ExamAttempt attempt;
        bool created;
        await using (var transaction = await _rooms.BeginOperationAsync(cancellationToken))
        {
            (attempt, created) = await CommitAsync(transaction, _ => CreateAsync(scheduleId, studentId, cancellationToken), cancellationToken);
        }

        // Existing attempts (including terminal ones) are returned through the same locked recovery path.
        return new ExamAttemptStartResult(await RecoverAsync(attempt.AttemptId, studentId, cancellationToken), created);
    }

    private async Task<(ExamAttempt Attempt, bool Created)> CreateAsync(Guid scheduleId, Guid studentId, CancellationToken cancellationToken)
    {
        var schedule = await _rooms.GetScheduleAsync(scheduleId, cancellationToken) ?? throw NotFound("Exam schedule not found.");
        var enrollment = await _rooms.GetOwnEnrollmentAsync(scheduleId, studentId, cancellationToken) ?? throw NotFound("Your exam enrollment was not found.");
        var existing = await _attempts.GetByEnrollmentAsync(enrollment.EnrollmentId, cancellationToken);
        if (existing is not null)
        {
            return (existing, false);
        }

        var now = Now();
        var exam = schedule.ExamSubject;
        var shift = schedule.ExamShift;
        var user = enrollment.Student.AppUser;
        Require(enrollment.Status == ExamEnrollmentStatus.Registered && user.Role == UserRole.Student && user.Status == UserStatus.Active && enrollment.Student.EnrollmentStatus == EnrollmentStatus.Studying, ExamAttemptError.Conflict, "EXAM_UNAVAILABLE", "This exam is not available for your account.");
        Require(schedule.Status == ExamScheduleStatus.Open && schedule.OpenedAt.HasValue, ExamAttemptError.Conflict, "EXAM_NOT_OPEN", "The exam room has not been opened.");
        Require(shift.Status == ExamShiftStatus.Planned && schedule.EffectiveRoom.IsActive, ExamAttemptError.Conflict, "EXAM_UNAVAILABLE", "Room or shift is unavailable.");
        Require(now >= schedule.EntryOpensAt && now >= shift.StartsAt && now < schedule.EntryClosesAt && now < shift.EndsAt, ExamAttemptError.Conflict, "ENTRY_WINDOW_CLOSED", "It is outside the allowed time to start this exam.");
        var sheet = await _rooms.GetSheetAsync(enrollment.EnrollmentId, cancellationToken);
        Require(sheet is not null && sheet.AttendanceStatus == ExamAttendanceStatus.Present && sheet.CheckedInAt.HasValue && sheet.Seat.ExamRoomId == schedule.EffectiveRoomId && sheet.Seat.IsAvailable, ExamAttemptError.Conflict, "CHECK_IN_REQUIRED", "You must be checked in at an available seat before starting.");
        Require(!ExamCameraPolicy.RequiresCameraSeat(exam.CameraRequired, exam.CameraUnavailablePolicy) || sheet!.Seat.HasCamera, ExamAttemptError.Conflict, "CAMERA_REQUIRED_UNAVAILABLE", "This exam requires a seat with a camera.");
        var paper = schedule.ExamPaperId.HasValue ? await _rooms.GetPaperAsync(schedule.ExamPaperId.Value, cancellationToken) : null;
        Require(paper is not null && paper.Status == ExamPaperStatus.Published && paper.ExamSubjectId == schedule.ExamSubjectId && paper.Questions.Count > 0, ExamAttemptError.Conflict, "PAPER_UNAVAILABLE", "No published paper is available for this exam.");
        // Full duration plus approved extra time; never silently shortened to fit the shift.
        var deadline = now.AddMinutes(exam.DurationMinutes + enrollment.ExtraTimeMinutes);
        Require(exam.DurationMinutes > 0 && enrollment.ExtraTimeMinutes >= 0 && deadline <= shift.EndsAt, ExamAttemptError.Conflict, "TIMING_CONFIGURATION_CONFLICT", "The exam duration including extra time does not fit in the remaining shift.");
        if (_activities.Enabled)
        {
            Require(enrollment.ActivityConsentAt.HasValue && enrollment.ActivityPolicyVersion == _activities.PolicyVersion,
                ExamAttemptError.Conflict, "ACTIVITY_CONSENT_REQUIRED", "Accept the activity policy before starting the exam.");
        }
        var recordingRequired = _proctoring.Enabled && exam.CameraRequired;
        var recordingRetentionDays = 0;
        if (recordingRequired)
        {
            Require(enrollment.RecordingConsentAt.HasValue && enrollment.ConsentPolicyVersion == _proctoring.PolicyVersion,
                ExamAttemptError.Conflict, "RECORDING_CONSENT_REQUIRED", "Accept the recording policy before starting the exam.");
            Require(exam.RecordingRetentionDays is >= 0 and <= 3650, ExamAttemptError.Conflict,
                "INVALID_RECORDING_POLICY", "Recording retention must be between 0 and 3650 days.");
            recordingRetentionDays = exam.RecordingRetentionDays;
            if (recordingRetentionDays == 0)
            {
                recordingRetentionDays = _proctoring.DefaultRetentionDays;
            }
        }
        var attempt = new ExamAttempt
        {
            EnrollmentId = enrollment.EnrollmentId,
            ScenarioSnapshot = paper!.ScenarioSnapshot,
            ActivityLoggingEnabled = _activities.Enabled,
            ActivityPolicyVersion = _activities.Enabled ? _activities.PolicyVersion : null,
            ActivityRetentionDays = _activities.Enabled ? _activities.RetentionDays : 0,
            ActivityUploadGraceSeconds = _activities.Enabled ? _activities.UploadGraceSeconds : 0,
            RecordingRequired = recordingRequired,
            RecordingRetentionDays = recordingRetentionDays,
            RecordingPolicyVersion = recordingRequired ? _proctoring.PolicyVersion : null,
            RecordingCameraUnavailablePolicy = recordingRequired ? exam.CameraUnavailablePolicy : null,
            RecordingUploadGraceSeconds = recordingRequired ? _proctoring.UploadGraceSeconds : 0,
            ExamPaperId = paper!.ExamPaperId,
            PaperVersion = paper.Version,
            Status = ExamAttemptStatus.Active,
            StartedAt = now,
            DeadlineAt = deadline,
            ShiftEndsAt = shift.EndsAt,
            DurationMinutes = exam.DurationMinutes,
            ExtraTimeMinutes = enrollment.ExtraTimeMinutes,
            CreatedAt = now
        };
        var preserveQuestionOrder = ReadScenario(attempt.ScenarioSnapshot)?.PreserveQuestionOrder ?? paper.PreserveQuestionOrder;
        if (exam.RequiresSealing)
        {
            using var reference = JsonDocument.Parse(paper.Questions.First().QuestionSnapshot);
            var versionId = reference.RootElement.GetProperty("sealedVersion").GetGuid();
            Require(_snapshotReader is not null, ExamAttemptError.Conflict, "PAPER_UNAVAILABLE", "Snapshot reader is unavailable.");
            var sealedContent = await _snapshotReader!.ReadAsync(versionId, cancellationToken);
            Require(sealedContent.DurationMinutes == exam.DurationMinutes && sealedContent.PaperId == paper.ExamPaperId, ExamAttemptError.Conflict, "PAPER_UNAVAILABLE", "Sealed settings do not match the exam.");
            attempt.PaperVersionId = versionId;
            attempt.ScenarioSnapshot = null;
            preserveQuestionOrder = sealedContent.Scenario?.PreserveQuestionOrder ?? !sealedContent.ShuffleQuestions;
            attempt.SnapshotScoringPolicy = (LearnAble.BE.Repositories.Enums.ExamScoringPolicy)(int)sealedContent.ScoringPolicy;
            attempt.SnapshotVersion = 2;
        }

        var source = paper.Questions.OrderBy(x => x.DisplayOrder).ToList();
        if (exam.ShuffleQuestions && !preserveQuestionOrder)
        {
            Shuffle(source);
        }

        for (var index = 0; index < source.Count; index++)
        {
            var question = source[index];
            var frozen = _snapshotReader is null ? Read<FrozenQuestion>(question.QuestionSnapshot) : await _snapshotReader.ReadQuestionAsync(question.QuestionSnapshot, question.ExamQuestionId, cancellationToken);
            var hasChoices = frozen.QuestionType is LearnAble.BE.Services.Enums.QuestionType.Single or
                LearnAble.BE.Services.Enums.QuestionType.Multiple;
            Require(ExamImageRules.Valid(frozen) && (hasChoices ? frozen.Options.Count >= 2 : frozen.Options.Count == 0) &&
                (frozen.QuestionType != LearnAble.BE.Services.Enums.QuestionType.Coding || Coding.CodingQuestionRules.IsValid(frozen.Coding)), ExamAttemptError.Conflict, "PAPER_UNAVAILABLE", "The selected paper contains an invalid question.");
            var options = frozen.Options.OrderBy(x => x.OriginalDisplayOrder).Select(x => x.OptionId).ToList();
            if (exam.ShuffleOptions)
            {
                Shuffle(options);
            }

            attempt.Questions.Add(new AttemptQuestionSnapshot { AttemptId = attempt.AttemptId, ExamQuestionId = question.ExamQuestionId, Position = index + 1, QuestionType = frozen.QuestionType.ToPersistence(), ContentSnapshot = question.QuestionSnapshot, OptionOrder = Write(options), MaxScore = question.MaxScore });
        }

        _attempts.AddAttempt(attempt);
        _attempts.AddAudit(new AuditLog { ActorId = studentId, Action = "StartExamAttempt", EntityType = "ExamAttempt", EntityId = attempt.AttemptId, OccurredAt = now, Changes = Write(new { universityId = exam.Subject.UniversityId, examScheduleId = scheduleId, enrollmentId = enrollment.EnrollmentId, examPaperId = paper.ExamPaperId, startedAt = now, deadlineAt = deadline }) });
        return (attempt, true);
    }

    private static void Shuffle<T>(IList<T> items)
    {
        for (var i = items.Count - 1; i > 0; i--)
        {
            var j = RandomNumberGenerator.GetInt32(i + 1);
            (items[i], items[j]) = (items[j], items[i]);
        }
    }

    public async Task<ExamAttemptSessionDto> GetByScheduleAsync(Guid scheduleId, Guid studentId, CancellationToken cancellationToken)
    {
        var enrollment = await _rooms.GetOwnEnrollmentAsync(scheduleId, studentId, cancellationToken) ?? throw NotFound("Your exam enrollment was not found.");
        var attempt = await _attempts.GetByEnrollmentAsync(enrollment.EnrollmentId, cancellationToken) ?? throw new ExamAttemptException(ExamAttemptError.NotFound, "ATTEMPT_NOT_STARTED", "No attempt has been started for this schedule.");
        return await RecoverAsync(attempt.AttemptId, studentId, cancellationToken);
    }

    public Task<ExamAttemptSessionDto> GetAsync(Guid attemptId, Guid studentId, CancellationToken cancellationToken)
    {
        return RecoverAsync(attemptId, studentId, cancellationToken);
    }

    private async Task<ExamAttemptSessionDto> RecoverAsync(Guid attemptId, Guid studentId, CancellationToken cancellationToken)
    {
        ExamAttempt attempt;
        await using (var transaction = await _attempts.BeginAttemptAsync(attemptId, cancellationToken))
        {
            attempt = await CommitAsync(transaction, async scope =>
            {
                var owned = await GetOwnedAsync(attemptId, studentId, cancellationToken);
                await FinalizeIfDueAsync(await LoadStateAsync(owned, cancellationToken), Now(), studentId, scope, cancellationToken);
                return owned;
            }, cancellationToken);
        }

        return await BuildSessionAsync(attempt, cancellationToken);
    }

    private async Task<ExamAttemptSessionDto> BuildSessionAsync(ExamAttempt attempt, CancellationToken cancellationToken)
    {
        var questions = await _attempts.GetQuestionsAsync(attempt.AttemptId, cancellationToken);
        var answers = await _attempts.GetAnswersAsync(attempt.AttemptId, cancellationToken);
        var now = Now();
        var expiresAt = now.Add(PlaybackLifetime);
        var projected = new List<StudentQuestionDto>(questions.Count);
        foreach (var question in questions)
        {
            projected.Add(await ProjectAsync(question, expiresAt, cancellationToken));
        }

        var remaining = Math.Max(0, (long)Math.Ceiling((attempt.DeadlineAt - now).TotalSeconds));
        return new ExamAttemptSessionDto(attempt.AttemptId, attempt.EnrollmentId, attempt.Enrollment.ExamScheduleId, attempt.ExamPaperId, attempt.PaperVersion, attempt.Status.ToContract(), attempt.StartedAt, attempt.DeadlineAt, now, attempt.Status == ExamAttemptStatus.Active ? remaining : 0, attempt.DurationMinutes, attempt.ExtraTimeMinutes, attempt.SnapshotVersion, projected, answers.OrderBy(x => questions.FindIndex(q => q.ExamQuestionId == x.ExamQuestionId)).Select(x => new StoredAnswerDto(x.ExamQuestionId, Read<AnswerPayloadDto>(x.AnswerPayload), x.Revision, x.LastOperationId, x.ServerSavedAt)).ToList(), attempt.ReceiptJson is null ? null : Read<ExamReceiptDto>(attempt.ReceiptJson), await Exams.ExamScenarioPlayback.ReadAttemptAsync(attempt.ScenarioSnapshot, attempt.PaperVersionId, _snapshotReader, audio => PlaybackAsync(audio, now.AddMinutes(10), cancellationToken), cancellationToken));
    }

    // Strict allowlist: correct-answer flags, reference answers, grading criteria and storage keys never leave the server.
    private async Task<StudentQuestionDto> ProjectAsync(AttemptQuestionSnapshot question, DateTimeOffset expiresAt, CancellationToken cancellationToken)
    {
        var frozen = _snapshotReader is null ? Read<FrozenQuestion>(question.ContentSnapshot) : await _snapshotReader.ReadQuestionAsync(question.ContentSnapshot, question.ExamQuestionId, cancellationToken);
        var byId = frozen.Options.ToDictionary(x => x.OptionId);
        var options = new List<StudentOptionDto>();
        foreach (var(optionId, index)in Read<List<Guid>>(question.OptionOrder).Select((id, index) => (id, index)))
        {
            var option = byId[optionId];
            var label = index < 26 ? ((char)('A' + index)).ToString() : (index + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
            options.Add(new StudentOptionDto(optionId, index + 1, label, option.Content, await PlaybackAsync(option.Audio, expiresAt, cancellationToken)));
        }

        var images = new List<ExamImageView>();
        foreach (var image in (frozen.Images ?? Array.Empty<ExamImage>()).OrderBy(image => image.DisplayOrder))
        {
            var url = image.Asset.StorageVersionId is not null && _snapshotReader is not null
                ? await _snapshotReader.AssetUrlAsync(image.Asset, expiresAt, cancellationToken)
                : await _storage.GetReadUrlAsync(image.Asset.Bucket, image.Asset.ObjectKey, expiresAt, cancellationToken);
            images.Add(new(image.ImageId, image.Description, image.DisplayOrder, image.Width, image.Height, image.Asset.ContentType, url, expiresAt));
        }
        var coding = Coding.CodingQuestionRules.Project(frozen.Coding);
        if (coding is not null)
        {
            coding = coding with
            {
                InputAudio = await PlaybackAsync(frozen.CodingInputAudio, expiresAt, cancellationToken),
                OutputAudio = await PlaybackAsync(frozen.CodingOutputAudio, expiresAt, cancellationToken)
            };
        }
        return new StudentQuestionDto(question.ExamQuestionId, question.QuestionType.ToContract(), question.Position, frozen.Content, frozen.MaxWords, await PlaybackAsync(frozen.Audio, expiresAt, cancellationToken), options, images, LearnAble.BE.Services.Questions.EssayAnswerFormats.Effective(frozen.QuestionType, frozen.AnswerFormat), coding);
    }

    private static ExamScenarioSnapshot? ReadScenario(string? json) => string.IsNullOrWhiteSpace(json) ? null : Read<ExamScenarioSnapshot>(json);

    private async Task<AttemptPlaybackDto?> PlaybackAsync(ExamAudio? audio, DateTimeOffset expiresAt, CancellationToken cancellationToken)
    {
        if (audio is null || string.IsNullOrWhiteSpace(audio.Bucket) || string.IsNullOrWhiteSpace(audio.ObjectKey))
        {
            return null;
        }

        return new AttemptPlaybackDto(audio.StorageVersionId is not null && _snapshotReader is not null ? await _snapshotReader.AudioUrlAsync(audio, expiresAt, cancellationToken) : await _storage.GetReadUrlAsync(audio.Bucket, audio.ObjectKey, expiresAt, cancellationToken), expiresAt);
    }

    public async Task<OperationStatusResultDto> GetOperationStatusesAsync(
        Guid attemptId,
        Guid studentId,
        IReadOnlyCollection<Guid> operationIds,
        CancellationToken cancellationToken
    )
    {
        Require(operationIds.Count is >= 1 and <= MaxOperationStatusIds && operationIds.Distinct().Count() == operationIds.Count && !operationIds.Contains(Guid.Empty), ExamAttemptError.InvalidRequest, "VALIDATION_FAILED", $"Provide 1 to {MaxOperationStatusIds} distinct operation IDs.");
        await GetOwnedAsync(attemptId, studentId, cancellationToken);
        var known = (await _attempts.GetOperationsAsync(attemptId, operationIds, cancellationToken)).ToDictionary(x => x.OperationId);
        var operations = operationIds.Select(id => known.TryGetValue(id, out var operation) ? new OperationStatusDto(id, true, operation.OperationType.ToContract(), operation.AcceptedRevision, operation.ProcessedAt) : new OperationStatusDto(id, false, null, null, null)).ToList();
        return new OperationStatusResultDto(attemptId, operations, Now());
    }
}
