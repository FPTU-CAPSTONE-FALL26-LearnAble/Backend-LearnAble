using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Questions;
using P = LearnAble.BE.Repositories.Enums;
namespace LearnAble.BE.Services.Implementations;

public sealed partial class PracticeService(IPracticeRepository repository, IPracticeMaintenanceRepository maintenance,
    IUniversityAccessContext access, IExamGradingEngine grading, IExamObjectStorage storage, TimeProvider time, Coding.CodingJobService coding,
    IPracticeSelfPacedRepository? selfPaced = null, IResultReleaseRepository? resultReleases = null) : IPracticeService, IPracticeSelfPacedService
{
    private Coding.CodingJobService CodingJobs { get; } = coding;

    internal Tenancy.CodingWorkerUniversity? WorkerUniversity { get; set; }

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private DateTimeOffset Now => time.GetUtcNow();
    private static void Require(bool valid, string message, ExamError error = ExamError.Conflict)
    { if (!valid) throw new ExamAuthoringException(error, message); }
    private async Task<Guid> Actor(bool student, CancellationToken token)
    {
        if (access.IsSystemAdministrator || access.UserId is not Guid id || access.Role != (student ? "Student" : "Lecturer"))
            throw new AccessDeniedException(student ? "A Student account is required." : "A Lecturer account is required.");
        var user = await repository.UserAsync(id, token);
        if (user is null || user.Status != P.UserStatus.Active || user.UniversityId != access.UniversityId ||
            user.Role != (student ? P.UserRole.Student : P.UserRole.Lecturer)) throw new AccessDeniedException("An active account in this university is required.");
        if (student) Require(user.StudentProfile?.EnrollmentStatus == P.EnrollmentStatus.Studying, "Student must be studying.");
        return id;
    }
    private async Task<T> InSession<T>(Guid id, bool student, Func<PracticeSession, Guid, Guid, Task<T>> action, CancellationToken token, bool write = true)
    {
        var actor = await Actor(student, token);
        await using var transaction = await repository.BeginAsync(token);
        var session = await repository.GetAsync(id, true, token, student ? actor : null) ?? throw new ExamAuthoringException(ExamError.NotFound, "Practice session not found.");
        Require(session.ExamPaper.ExamSubject.Subject.UniversityId == access.UniversityId &&
            (student ? session.Participants.Any(x => x.StudentId == actor) && session.Status != "Draft" : session.ExamPaper.ExamSubject.CreatedBy == actor),
            "Practice session not found.", ExamError.NotFound);
        var previous = session.Revision;
        var finalized = await FinalizeExpiredAsync(session, Now, token);
        if (write || finalized) session.Revision = Guid.NewGuid();
        var result = await action(session, actor, previous);
        if (write || finalized) await repository.SaveAsync(token);
        if (transaction is not null) await transaction.CommitAsync(token);
        return result;
    }
    private static void Revision(Guid expected, Guid actual) => Require(expected != Guid.Empty && expected == actual, "Practice session changed. Reload and retry.", ExamError.PreconditionFailed);
    private string Status(PracticeSession session) => session.Status is "Scheduled" or "Open"
        ? Now >= session.ClosesAt ? "Closed" : session.Status == "Open" || Now >= session.OpensAt ? "Open" : "Scheduled" : session.Status;
    private PracticeSessionDto Map(PracticeSession session) => new(session.PracticeSessionId, session.ExamPaper.ExamSubjectId,
        session.ExamPaperId, session.Name, Status(session), session.OpensAt!.Value, session.ClosesAt!.Value, session.DurationMinutes!.Value,
        session.Participants.Count, session.Revision, session.ReleasedAt);
    private static List<PracticeFrozenQuestion> Frozen(string json) => JsonSerializer.Deserialize<List<PracticeFrozenQuestion>>(json, Json)!;
    private void Audit(PracticeSession session, Guid actor, string action) => repository.Audit(new AuditLog
    {
        ActorId = actor,
        EntityId = session.PracticeSessionId,
        EntityType = "PracticeSession",
        Action = action,
        Changes = JsonSerializer.Serialize(new { universityId = session.ExamPaper.ExamSubject.Subject.UniversityId, studentIds = session.Participants.Select(p => p.StudentId).ToArray() }),
        OccurredAt = Now
    });

    public async Task<PracticeSessionDto> CreateAsync(CreatePracticeSessionRequest request, CancellationToken token)
    {
        var actor = await Actor(false, token);
        Require(!string.IsNullOrWhiteSpace(request.Name) && request.Name.Length <= 250 && request.DurationMinutes is >= 1 and <= 1440 &&
            request.ClosesAt > request.OpensAt && request.ClosesAt > Now, "Invalid name, duration or time window.", ExamError.InvalidRequest);
        await using var transaction = await repository.BeginAsync(token);
        var paper = await repository.PaperAsync(request.ExamPaperId, token) ?? throw new ExamAuthoringException(ExamError.NotFound, "Paper not found.");
        var exam = paper.ExamSubject;
        Require(exam.CreatedBy == actor && exam.Subject.UniversityId == access.UniversityId, "Paper not found.", ExamError.NotFound);
        Require(exam.Purpose == "Practice" && !exam.RequiresSealing && !exam.CameraRequired && paper.Status == P.ExamPaperStatus.Published && exam.Status != P.ExamSubjectStatus.Archived,
            "Select a published Practice paper owned by this Lecturer.");
        var questions = paper.Questions.OrderBy(x => x.DisplayOrder).Select((q, i) => new PracticeFrozenQuestion(q.ExamQuestionId, i + 1, q.MaxScore,
            JsonSerializer.Deserialize<FrozenQuestion>(q.QuestionSnapshot, Json)!)).ToList();
        Require(questions.Count is > 0 and <= 100 && questions.All(q => q.Snapshot is not null && q.Snapshot.Purpose == LearnAble.BE.Services.Enums.QuestionPurpose.Practice && ExamImageRules.Valid(q.Snapshot)) && questions.Sum(q => q.MaxScore) >= exam.PassScore,
            "Practice paper snapshot is invalid.");
        var session = new PracticeSession
        {
            ExamPaperId = paper.ExamPaperId,
            ExamPaper = paper,
            Name = request.Name.Trim(),
            OpensAt = request.OpensAt.ToUniversalTime(),
            ClosesAt = request.ClosesAt.ToUniversalTime(),
            DurationMinutes = request.DurationMinutes,
            PassScore = exam.PassScore,
            ScenarioSnapshot = paper.ScenarioSnapshot,
            PreserveQuestionOrder = paper.PreserveQuestionOrder,
            SnapshotJson = JsonSerializer.Serialize(questions, Json)
        };
        repository.Add(session);
        Audit(session, actor, "CreatePracticeSession");
        await repository.SaveAsync(token);
        if (transaction is not null) await transaction.CommitAsync(token);
        return Map(session);
    }
    public async Task<List<PracticeSessionDto>> ListAsync(bool student, CancellationToken token)
    {
        var actor = await Actor(student, token);
        return (await repository.ListAsync(actor, student, token)).Select(Map).ToList();
    }
    public Task<PracticeSessionDto> SetStudentsAsync(Guid id, SetPracticeStudentsRequest request, CancellationToken token) => InSession(id, false, async (s, actor, revision) =>
    {
        Revision(request.ExpectedRevision, revision);
        Require(s.ReleasedAt is null && Status(s) is "Draft" or "Scheduled" or "Open", "The roster is closed.");
        Require(request.Students is not null && request.Students.Count is > 0 and <= 10000 && request.Students.All(x => x is not null) &&
            request.Students.Select(x => x.StudentId).Distinct().Count() == request.Students.Count &&
            request.Students.All(x => x.StudentId != Guid.Empty && x.ExtraTimeMinutes is >= 0 and <= 1440 && x.AccommodationNotes?.Length is not > 2000),
            "Provide 1-10000 unique students with valid extra time and notes.", ExamError.InvalidRequest);
        var users = await repository.StudentsAsync(request.Students.Select(x => x.StudentId).ToArray(), token);
        Require(users.Count == request.Students.Count && users.All(x => x.UniversityId == access.UniversityId && x.Role == P.UserRole.Student &&
            x.Status == P.UserStatus.Active && x.StudentProfile?.EnrollmentStatus == P.EnrollmentStatus.Studying), "All students must be active, studying and in this university.", ExamError.InvalidRequest);
        var wanted = request.Students.ToDictionary(x => x.StudentId);
        foreach (var old in s.Participants.ToList())
        {
            if (!wanted.TryGetValue(old.StudentId, out var next))
            {
                Require(old.Attempt is null, "A student who has started cannot be removed.");
                repository.Remove(old); s.Participants.Remove(old);
            }
            else
            {
                Require(old.Attempt is null || (old.ExtraTimeMinutes == next.ExtraTimeMinutes && old.AccommodationNotes == next.AccommodationNotes), "Started attempt settings cannot be changed.");
                old.ExtraTimeMinutes = next.ExtraTimeMinutes; old.AccommodationNotes = next.AccommodationNotes;
            }
        }
        foreach (var next in request.Students.Where(x => s.Participants.All(p => p.StudentId != x.StudentId)))
        {
            var participant = new PracticeParticipant { StudentId = next.StudentId, Student = users.Single(x => x.UserId == next.StudentId), ExtraTimeMinutes = next.ExtraTimeMinutes, AccommodationNotes = next.AccommodationNotes };
            s.Participants.Add(participant); repository.Add(participant);
        }
        Audit(s, actor, "SetPracticeStudents");
        return Map(s);
    }, token);
    public Task<PracticeSessionDto> TransitionAsync(Guid id, PracticeTransitionRequest request, CancellationToken token) => InSession(id, false, async (s, actor, revision) =>
    {
        Revision(request.ExpectedRevision, revision);
        switch (request.Action)
        {
            case "schedule": Require(s.Status == "Draft" && s.Participants.Count > 0 && s.ClosesAt > Now, "Only a populated Draft can be scheduled."); s.Status = "Scheduled"; break;
            case "open": Require(Status(s) is "Draft" or "Scheduled" && s.Participants.Count > 0 && s.ClosesAt > Now, "This session cannot be opened."); s.Status = "Open"; s.OpensAt = Now; break;
            case "close":
                Require(Status(s) == "Open", "Only an open session can be closed."); s.Status = "Closed"; s.ClosesAt = Now;
                foreach (var participant in s.Participants.Where(x => x.Attempt is { SubmittedAt: null }))
                {
                    await CompleteAsync(s, participant, Now, "LecturerClosed", token);
                }
                break;
            case "cancel": Require(Status(s) is "Draft" or "Scheduled" && s.Participants.All(x => x.Attempt is null), "Only an unstarted session can be cancelled."); s.Status = "Cancelled"; break;
            default: throw new ExamAuthoringException(ExamError.InvalidRequest, "Choose schedule, open, close or cancel.");
        }
        Audit(s, actor, "Practice:" + request.Action);
        return Map(s);
    }, token);
    public Task<PracticeAttemptDto> AttemptAsync(Guid id, bool start, CancellationToken token) => InSession(id, true, async (s, actor, _) =>
    {
        var participant = s.Participants.Single(x => x.StudentId == actor);
        if (participant.Attempt is null)
        {
            Require(start, "No attempt has been started.", ExamError.NotFound);
            Require(Status(s) == "Open", "Practice session is not open.");
            var deadline = Now.AddMinutes(s.DurationMinutes!.Value + participant.ExtraTimeMinutes);
            var questions = Frozen(s.SnapshotJson);
            if (s.ExamPaper.ExamSubject.ShuffleQuestions && !s.PreserveQuestionOrder) questions = questions.OrderBy(_ => RandomNumberGenerator.GetInt32(int.MaxValue)).ToList();
            questions = questions.Select((q, i) => q with
            {
                Position = i + 1,
                Snapshot = s.ExamPaper.ExamSubject.ShuffleOptions
                ? q.Snapshot with { Options = q.Snapshot.Options.OrderBy(_ => RandomNumberGenerator.GetInt32(int.MaxValue)).ToList() } : q.Snapshot
            }).ToList();
            participant.Attempt = new PracticeAttempt { ScenarioSnapshot = s.ScenarioSnapshot, PreserveQuestionOrder = s.PreserveQuestionOrder, StartedAt = Now, DeadlineAt = deadline < s.ClosesAt ? deadline : s.ClosesAt, SnapshotJson = JsonSerializer.Serialize(questions, Json) };
            repository.Add(participant.Attempt);
        }
        return await StudentAttempt(s, participant.Attempt, token);
    }, token, write: start);
    public Task<SaveAnswerResultDto> SaveAsync(Guid id, AnswerOperationDto request, CancellationToken token) => InSession(id, true, (s, actor, _) =>
    {
        var attempt = OwnAttempt(s, actor);
        Require(attempt.SubmittedAt is null && Now < attempt.DeadlineAt && Status(s) == "Open", "Attempt is closed.");
        ApplyAnswer(attempt, request);
        var saved = attempt.Answers.Single(x => x.QuestionId == request.AttemptQuestionId);
        return Task.FromResult(new SaveAnswerResultDto(attempt.PracticeAttemptId, request.AttemptQuestionId, request.OperationId, saved.Revision, saved.SavedAt ?? Now, Now, attempt.DeadlineAt!.Value,
            LearnAble.BE.Services.Enums.ExamAttemptStatus.Active));
    }, token);
    public Task<PracticeAttemptDto> SubmitAsync(Guid id, SubmitAttemptRequest request, CancellationToken token) => InSession(id, true, async (s, actor, _) =>
    {
        var attempt = OwnAttempt(s, actor);
        if (attempt.SubmittedAt is null)
        {
            Require(request.OperationId != Guid.Empty && request.FinalAnswers is not null && request.FinalAnswers.Count <= 100 && request.FinalAnswers.All(x => x is not null) &&
                request.FinalAnswers.Select(x => x.AttemptQuestionId).Distinct().Count() == request.FinalAnswers.Count, "Invalid final answers.", ExamError.InvalidRequest);
            foreach (var answer in request.FinalAnswers) ApplyAnswer(attempt, answer);
            await CompleteAsync(s, s.Participants.Single(participant => participant.StudentId == actor), Now, "Student", token);
            StageSubmissionNotification(s, attempt, actor);
        }
        return await StudentAttempt(s, attempt, token);
    }, token);
    private static PracticeAttempt OwnAttempt(PracticeSession s, Guid actor) => s.Participants.Single(x => x.StudentId == actor).Attempt
        ?? throw new ExamAuthoringException(ExamError.NotFound, "Attempt not found.");
    private void StageSubmissionNotification(PracticeSession session, PracticeAttempt attempt, Guid studentId)
    {
        if (!Frozen(attempt.SnapshotJson).Any(q => q.Snapshot.QuestionType == LearnAble.BE.Services.Enums.QuestionType.Essay)) return;
        var lecturerId = session.ExamPaper.ExamSubject.CreatedBy;
        var now = Now;
        var notification = new Notification
        {
            UniversityId = session.ExamPaper.ExamSubject.Subject.UniversityId,
            CreatedBy = studentId,
            Title = "Practice submission needs grading",
            Content = $"{attempt.Participant.Student.FullName} submitted {session.Name} for manual grading.",
            NotificationType = P.NotificationType.PracticeSubmissionNeedsGrading,
            RelatedEntityType = "PracticeAttempt",
            RelatedEntityId = attempt.PracticeAttemptId,
            ActionUrl = session.Mode == "SelfPaced"
                ? $"/api/v1/lecturer/practice-attempts/{attempt.PracticeAttemptId:D}/grading"
                : $"/api/v1/lecturer/practice-sessions/{session.PracticeSessionId:D}/attempts/{attempt.PracticeAttemptId:D}/grading",
            DeduplicationKey = $"practice-attempt:{attempt.PracticeAttemptId:D}:submitted",
            AudienceConfig = "{}",
            Status = P.NotificationStatus.Published,
            PublishedAt = now,
            CreatedAt = now,
            UpdatedAt = now
        };
        repository.AddSubmissionNotification(notification, new UserNotification
        {
            NotificationId = notification.NotificationId, UserId = lecturerId, ReceivedAt = now
        });
    }
    private void ApplyAnswer(PracticeAttempt attempt, AnswerOperationDto request)
    {
        Require(request.Answer is not null && request.OperationId != Guid.Empty && request.BaseRevision >= 0 && request.Revision > 0 && request.Revision == request.BaseRevision + 1,
            "Invalid answer revision.", ExamError.InvalidRequest);
        var question = Frozen(attempt.SnapshotJson).SingleOrDefault(q => q.QuestionId == request.AttemptQuestionId);
        Require(question is not null, "Question not found.", ExamError.NotFound);
        var answer = request.Answer;
        var options = answer.SelectedOptionIds ?? [];
        Require(answer.Kind == question!.Snapshot.QuestionType && options.Distinct().Count() == options.Count && options.All(id => question.Snapshot.Options.Any(o => o.OptionId == id)), "Invalid answer kind or options.", ExamError.InvalidRequest);
        if (answer.Kind == LearnAble.BE.Services.Enums.QuestionType.Coding)
        {
            Require(answer.Text is null && answer.SelectedOptionIds is null &&
                Coding.CodingQuestionRules.IsValidSource(answer.LanguageCode, answer.SourceCode) &&
                Coding.CodingQuestionRules.Allows(question.Snapshot.Coding, answer.LanguageCode),
                "Invalid Coding answer.", ExamError.InvalidRequest);
        }
        else
        {
            Require(answer.SourceCode is null && answer.LanguageCode is null, "Code is only supported for Coding questions.", ExamError.InvalidRequest);
        }

        if (answer.Kind == LearnAble.BE.Services.Enums.QuestionType.Essay)
        {
            Require(options.Count == 0 && answer.Text?.Length is not > 100000 && (question.Snapshot.MaxWords is null ||
                (answer.Text ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length <= question.Snapshot.MaxWords), "Invalid essay answer.", ExamError.InvalidRequest);
        }
        else Require(string.IsNullOrEmpty(answer.Text) && (answer.Kind != LearnAble.BE.Services.Enums.QuestionType.Single || options.Count <= 1), "Invalid choice answer.", ExamError.InvalidRequest);
        var payload = JsonSerializer.Serialize(answer, Json);
        var current = attempt.Answers.SingleOrDefault(x => x.QuestionId == request.AttemptQuestionId);
        if (current?.OperationId == request.OperationId)
        {
            // PostgreSQL jsonb normalizes whitespace/property order; compare the answer values.
            var saved = JsonSerializer.Deserialize<AnswerPayloadDto>(current.PayloadJson, Json)!;
            Require(current.Revision == request.Revision && saved.Kind == answer.Kind && saved.Text == answer.Text &&
                saved.SourceCode == answer.SourceCode && saved.LanguageCode == answer.LanguageCode &&
                (saved.SelectedOptionIds ?? []).OrderBy(id => id).SequenceEqual(options.OrderBy(id => id)),
                "Operation ID was reused with different data.");
            return;
        }
        Require((current?.Revision ?? 0) == request.BaseRevision, "Answer revision conflict.");
        if (current is null) { current = new PracticeAnswer { QuestionId = request.AttemptQuestionId }; attempt.Answers.Add(current); }
        current.PayloadJson = payload; current.Revision = request.Revision; current.OperationId = request.OperationId; current.SavedAt = Now;
    }
    private async Task CompleteAsync(PracticeSession session, PracticeParticipant participant, DateTimeOffset at, string reason, CancellationToken token, PracticeAttempt? selected = null)
    {
        var attempt = selected ?? participant.Attempt!;
        attempt.SubmittedAt = at; attempt.SubmissionReason = reason;
        attempt.Status = "Submitted"; attempt.Revision = Guid.NewGuid();
        foreach (var question in Frozen(attempt.SnapshotJson))
        {
            var answer = attempt.Answers.SingleOrDefault(x => x.QuestionId == question.QuestionId);
            if (answer is null) { answer = new PracticeAnswer { QuestionId = question.QuestionId, PayloadJson = "null" }; attempt.Answers.Add(answer); }
            var payload = JsonSerializer.Deserialize<AnswerPayloadDto>(answer.PayloadJson, Json);
            if (question.Snapshot.QuestionType == LearnAble.BE.Services.Enums.QuestionType.Coding)
            {
                await CodingJobs.FinalizeAsync(session.ExamPaper.ExamSubject.Subject.UniversityId, participant.StudentId,
                    attempt.PracticeAttemptId, true, question.QuestionId, payload, answer.Revision, token);
                continue;
            }

            answer.GradedAt = Now;
            answer.Score = grading.Grade(question.Snapshot, question.MaxScore, payload, LearnAble.BE.Services.Enums.ExamScoringPolicy.AllOrNothing);
        }
    }
    private async Task<bool> FinalizeExpiredAsync(PracticeSession session, DateTimeOffset now, CancellationToken token)
    {
        var due = session.Participants.Where(participant => participant.Attempt is { SubmittedAt: null } attempt &&
            attempt.DeadlineAt <= now).ToList();
        foreach (var participant in due)
        {
            await CompleteAsync(session, participant, participant.Attempt!.DeadlineAt!.Value, "Deadline", token);
        }

        return due.Count > 0;
    }

    public async Task FinalizeDueAsync(CancellationToken token)
    {
        await FinalizeSelfPacedDueAsync(token);
        foreach (var due in await maintenance.DueAsync(Now, token))
        {
            if (WorkerUniversity is not null)
            {
                WorkerUniversity.UniversityId = due.ExamPaper.ExamSubject.Subject.UniversityId;
            }

            await using var transaction = await repository.BeginAsync(token);
            var session = await repository.GetAsync(due.PracticeSessionId, true, token);
            if (session is not null && await FinalizeExpiredAsync(session, Now, token))
            {
                session.Revision = Guid.NewGuid();
                await repository.SaveAsync(token);
            }

            if (transaction is not null)
            {
                await transaction.CommitAsync(token);
            }
        }
    }
    private async Task<PracticeAttemptDto> StudentAttempt(PracticeSession session, PracticeAttempt attempt, CancellationToken token)
    {
        var expires = Now.AddMinutes(10);
        async Task<AttemptPlaybackDto?> Audio(ExamAudio? audio) => audio is null ? null : new(await storage.GetReadUrlAsync(audio.Bucket, audio.ObjectKey, expires, token), expires);
        var questions = new List<StudentQuestionDto>();
        foreach (var question in Frozen(attempt.SnapshotJson))
        {
            var frozen = question.Snapshot;
            var options = new List<StudentOptionDto>();
            foreach (var option in frozen.Options)
                options.Add(new(option.OptionId, options.Count + 1, ((char)('A' + options.Count)).ToString(), option.Content, await Audio(option.Audio)));
            var images = new List<ExamImageView>();
            foreach (var image in frozen.Images ?? []) images.Add(new(image.ImageId, image.Description, image.DisplayOrder, image.Width, image.Height, image.Asset.ContentType,
                await storage.GetReadUrlAsync(image.Asset.Bucket, image.Asset.ObjectKey, expires, token), expires));
            var codingView = Coding.CodingQuestionRules.Project(frozen.Coding);
            if (codingView is not null)
            {
                codingView = codingView with { InputAudio = await Audio(frozen.CodingInputAudio), OutputAudio = await Audio(frozen.CodingOutputAudio) };
            }
            questions.Add(new(question.QuestionId, frozen.QuestionType, question.Position, frozen.Content, frozen.MaxWords, await Audio(frozen.Audio), options, images,
                EssayAnswerFormats.Effective(frozen.QuestionType, frozen.AnswerFormat), codingView));
        }
        var answers = attempt.Answers.Where(x => x.Revision > 0).Select(x => new StoredAnswerDto(x.QuestionId, JsonSerializer.Deserialize<AnswerPayloadDto>(x.PayloadJson, Json)!, x.Revision, x.OperationId, x.SavedAt ?? attempt.StartedAt)).ToList();
        return new(attempt.PracticeAttemptId, session.PracticeSessionId, attempt.SubmittedAt.HasValue ? "Submitted" : "Active", attempt.StartedAt, attempt.DeadlineAt,
            attempt.SubmittedAt, attempt.SubmissionReason, Now, questions, answers,
            await Exams.ExamScenarioPlayback.ReadAsync(attempt.ScenarioSnapshot, Audio), attempt.AttemptNumber, attempt.Revision);
    }
}
