using System.Security.Cryptography;
using System.Text.Json;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.Services.Implementations;

public sealed partial class PracticeService
{
    public async Task<PracticeAttemptDto> StartSelfPacedAsync(Guid id, Guid operationId, CancellationToken ct)
    {
        var actor = await Actor(true, ct); Require(operationId != Guid.Empty, "operationId is required.", ExamError.InvalidRequest);
        await using var transaction = await repository.BeginAsync(ct);
        await Self.LockStartAsync(id, actor, ct); await Self.LockActivityAsync(id, false, ct);
        var activity = await Self.ActivityAsync(id, ct);
        Require(activity is not null && activity.ExamPaper.ExamSubject.Subject.UniversityId == access.UniversityId, "Activity not found.", ExamError.NotFound);
        var participant = await Self.ParticipantAsync(id, actor, ct);
        if (participant is not null)
        {
            var previous = await Self.StartOperationAsync(participant.PracticeParticipantId, operationId, ct);
            if (previous is not null)
            {
                previous = (await Self.AttemptAsync(previous.PracticeAttemptId, actor, true, true, ct))!;
                await ExpireSelfAttempt(previous, ct); await repository.SaveAsync(ct);
                if (transaction is not null) { await transaction.CommitAsync(ct); }
                return await SelfAttemptView(previous, ct);
            }
        }
        Require(await Self.EligibleAsync(id, actor, ct), "Activity is unpublished or not available to this student.");
        if (participant is null)
        {
            participant = new PracticeParticipant { PracticeSessionId = id, Session = activity!, StudentId = actor, Student = (await repository.UserAsync(actor, ct))! };
            repository.Add(participant);
            // Tenant validation resolves an attempt's school through its persisted participant.
            await repository.SaveAsync(ct);
        }
        var active = await Self.ActiveAsync(participant.PracticeParticipantId, ct);
        if (active is not null)
        {
            active = (await Self.AttemptAsync(active.PracticeAttemptId, actor, true, true, ct))!;
            await ExpireSelfAttempt(active, ct);
            if (active.Status == "Active") { throw new PracticeActiveAttemptException(active.PracticeAttemptId); }
            await repository.SaveAsync(ct);
        }
        var questions = Frozen(activity!.SnapshotJson);
        if (activity.ExamPaper.ExamSubject.ShuffleQuestions && !activity.PreserveQuestionOrder) { questions = questions.OrderBy(_ => RandomNumberGenerator.GetInt32(int.MaxValue)).ToList(); }
        questions = questions.Select((q, i) => q with
        {
            Position = i + 1,
            Snapshot = activity.ExamPaper.ExamSubject.ShuffleOptions ? q.Snapshot with { Options = q.Snapshot.Options.OrderBy(_ => RandomNumberGenerator.GetInt32(int.MaxValue)).ToList() } : q.Snapshot
        }).ToList();
        var attempt = new PracticeAttempt
        {
            Participant = participant,
            PracticeParticipantId = participant.PracticeParticipantId,
            AttemptNumber = await Self.NextNumberAsync(participant.PracticeParticipantId, ct),
            StartOperationId = operationId,
            StartedAt = Now,
            DeadlineAt = activity.DurationMinutes is int duration ? Now.AddMinutes(duration + participant.ExtraTimeMinutes) : null,
            PassScore = activity.PassScore,
            ShowAnswers = activity.ShowAnswers,
            ScenarioSnapshot = activity.ScenarioSnapshot,
            PreserveQuestionOrder = activity.PreserveQuestionOrder,
            SnapshotJson = JsonSerializer.Serialize(questions, Json)
        };
        repository.Add(attempt); Audit(activity, actor, "StartSelfPacedAttempt"); await repository.SaveAsync(ct);
        if (transaction is not null) { await transaction.CommitAsync(ct); }
        return await SelfAttemptView(attempt, ct);
    }
    private async Task<T> InSelfAttempt<T>(Guid id, bool student, Func<PracticeAttempt, Guid, Task<T>> action, CancellationToken ct)
    {
        var actor = await Actor(student, ct);
        await using var transaction = await repository.BeginAsync(ct);
        var attempt = await Self.AttemptAsync(id, actor, student, true, ct);
        Require(attempt is not null && attempt.Participant.Session.ExamPaper.ExamSubject.Subject.UniversityId == access.UniversityId, "Attempt not found.", ExamError.NotFound);
        await ExpireSelfAttempt(attempt!, ct);
        // Persist deadline completion even if the caller's requested write is now rejected.
        await repository.SaveAsync(ct);
        ExamAuthoringException? failure = null; T? value = default;
        try { value = await action(attempt!, actor); }
        catch (ExamAuthoringException error) { failure = error; }
        if (failure is null) { await repository.SaveAsync(ct); }
        if (transaction is not null) { await transaction.CommitAsync(ct); }
        if (failure is not null) { throw failure; }
        return value!;
    }
    private async Task ExpireSelfAttempt(PracticeAttempt attempt, CancellationToken ct)
    {
        if (attempt.Status == "Active" && attempt.DeadlineAt is { } deadline && deadline <= Now)
        { await CompleteAsync(attempt.Participant.Session, attempt.Participant, deadline, "Deadline", ct, attempt); }
    }
    private async Task<PracticeAttemptDto> SelfAttemptView(PracticeAttempt attempt, CancellationToken ct) =>
        (await StudentAttempt(attempt.Participant.Session, attempt, ct)) with { Status = attempt.Status };
    public Task<PracticeAttemptDto> SelfPacedAttemptAsync(Guid id, CancellationToken ct) => InSelfAttempt(id, true, (a, _) => SelfAttemptView(a, ct), ct);
    public Task<PracticeAnswerSavedDto> SaveSelfPacedAsync(Guid id, AnswerOperationDto request, CancellationToken ct) => InSelfAttempt(id, true, (a, _) =>
    {
        Require(a.Status == "Active", "Attempt is closed."); ApplyAnswer(a, request); a.Revision = Guid.NewGuid();
        var saved = a.Answers.Single(x => x.QuestionId == request.AttemptQuestionId);
        return Task.FromResult(new PracticeAnswerSavedDto(id, request.AttemptQuestionId, request.OperationId, saved.Revision, saved.SavedAt ?? Now, Now, a.DeadlineAt, a.Revision));
    }, ct);
    public Task<PracticeAttemptDto> SubmitSelfPacedAsync(Guid id, SubmitAttemptRequest request, CancellationToken ct) => InSelfAttempt(id, true, async (a, actor) =>
    {
        Require(request.OperationId != Guid.Empty, "operationId is required.", ExamError.InvalidRequest);
        if (a.Status == "Submitted") { return await SelfAttemptView(a, ct); }
        Require(a.Status == "Active", "Attempt is closed.");
        Require(request.FinalAnswers is not null && request.FinalAnswers.Count <= 100 && request.FinalAnswers.All(x => x is not null) &&
            request.FinalAnswers.Select(x => x.AttemptQuestionId).Distinct().Count() == request.FinalAnswers.Count, "Invalid final answers.", ExamError.InvalidRequest);
        foreach (var answer in request.FinalAnswers!) { ApplyAnswer(a, answer); }
        a.EndOperationId = request.OperationId;
        await CompleteAsync(a.Participant.Session, a.Participant, Now, "Student", ct, a);
        StageSubmissionNotification(a.Participant.Session, a, actor);
        Audit(a.Participant.Session, actor, "SubmitSelfPacedAttempt");
        return await SelfAttemptView(a, ct);
    }, ct);
    public Task<PracticeAttemptDto> AbandonSelfPacedAsync(Guid id, PracticeAttemptEndRequest request, CancellationToken ct) => InSelfAttempt(id, true, async (a, actor) =>
    {
        Require(request.OperationId != Guid.Empty, "operationId is required.", ExamError.InvalidRequest);
        if (a.Status == "Abandoned" && a.EndOperationId == request.OperationId) { return await SelfAttemptView(a, ct); }
        Require(a.Status == "Active", "Attempt is closed."); Revision(request.ExpectedRevision, a.Revision);
        a.Status = "Abandoned"; a.SubmittedAt = Now; a.SubmissionReason = "Abandoned"; a.EndOperationId = request.OperationId; a.Revision = Guid.NewGuid();
        Audit(a.Participant.Session, actor, "AbandonSelfPacedAttempt"); return await SelfAttemptView(a, ct);
    }, ct);
    private static PracticeResultRow SelfResult(PracticeAttempt a)
    {
        var result = Result(a.Participant.Session, a.Participant, a);
        if (a.Status == "Abandoned") { return result with { Participation = "Abandoned", GradingStatus = "NotGraded", AutoScore = null, ManualScore = null, TotalScore = null, ScoreOnTen = null, Passed = null }; }
        // A pending grade must not appear as a partial/zero final score.
        return result.GradingStatus == "Complete" ? result : result with { AutoScore = null, ManualScore = null, TotalScore = null, ScoreOnTen = null, Passed = null };
    }
    public async Task<PagedResult<PracticeAttemptHistoryDto>> HistorySelfPacedAsync(Guid activityId, bool student, PracticeActivityQuery query, CancellationToken ct)
    {
        var actor = await Actor(student, ct); ValidateActivityQuery(query);
        await ActivityAsync(activityId, student, ct);
        var activity = (await Self.ActivityAsync(activityId, ct))!;
        var frozen = Frozen(activity.SnapshotJson);
        var maxScore = frozen.Sum(q => q.MaxScore);
        var page = await Self.HistoryAsync(activityId, actor, student, frozen.Where(q => q.Snapshot.QuestionType == Enums.QuestionType.Essay).Select(q => q.QuestionId).ToList(), query.Page, query.PageSize, ct);
        return new()
        {
            PageNumber = query.Page,
            PageSize = query.PageSize,
            TotalCount = page.TotalCount,
            Items = page.Items.Select(a => new PracticeAttemptHistoryDto(a.AttemptId, a.AttemptNumber, a.Status, a.StartedAt, a.DeadlineAt, a.SubmittedAt, a.Revision,
                new(a.StudentId, a.StudentCode, a.StudentName, a.AttemptId, a.Status, a.StartedAt, a.SubmittedAt, a.DeadlineAt, a.SubmissionReason, a.GradingStatus,
                    a.AutoScore, a.ManualScore, a.TotalScore, maxScore, a.TotalScore.HasValue && maxScore > 0 ? decimal.Round(a.TotalScore.Value / maxScore * 10, 2) : null,
                    a.TotalScore.HasValue ? a.TotalScore >= a.PassScore : null))).ToList()
        };
    }
    public async Task<PracticeProgressDto> ProgressSelfPacedAsync(Guid id, CancellationToken ct)
    {
        var actor = await Actor(true, ct); await ActivityAsync(id, true, ct);
        var frozen = Frozen((await Self.ActivityAsync(id, ct))!.SnapshotJson);
        var summary = await Self.ProgressAsync(id, actor, frozen.Where(q => q.Snapshot.QuestionType == Enums.QuestionType.Essay).Select(q => q.QuestionId).ToList(), ct);
        return new(summary.TotalAttempts, summary.SubmittedAttempts, summary.AbandonedAttempts, summary.LatestAttemptId, summary.LatestScore,
            summary.BestAttemptId, summary.BestScore, frozen.Sum(q => q.MaxScore));
    }
    public Task<PracticeStudentResultDto> ResultSelfPacedAsync(Guid id, CancellationToken ct) => InSelfAttempt(id, true, async (a, _) =>
    {
        var result = SelfResult(a);
        var review = result.GradingStatus == "Complete" && a.ShowAnswers;
        return new PracticeStudentResultDto(result, review ? await GradeRowsWithImages(a, ct) : null, review ? await ScenarioView(a.ScenarioSnapshot, ct) : null);
    }, ct);
    public Task<PracticeGradingDto> GradingSelfPacedAsync(Guid id, CancellationToken ct) => InSelfAttempt(id, false, async (a, _) =>
    {
        Require(a.Status == "Submitted", "A submitted attempt is required.");
        return new PracticeGradingDto(id, a.Revision, await GradeRowsWithImages(a, ct), await ScenarioView(a.ScenarioSnapshot, ct));
    }, ct);
    public Task<PracticeGradingDto> GradeSelfPacedAsync(Guid id, Guid questionId, PracticeGradeRequest request, CancellationToken ct) => InSelfAttempt(id, false, async (a, actor) =>
    {
        Require(a.Status == "Submitted", "A submitted attempt is required."); Revision(request.ExpectedRevision, a.Revision);
        var question = Frozen(a.SnapshotJson).SingleOrDefault(q => q.QuestionId == questionId);
        Require(question?.Snapshot.QuestionType == Enums.QuestionType.Essay, "Select an essay question.", ExamError.InvalidRequest);
        Require(request.Score >= 0 && request.Score <= question!.MaxScore && decimal.Round(request.Score, 2) == request.Score && request.Feedback?.Length is not > 2000, "Invalid score or feedback.", ExamError.InvalidRequest);
        var answer = a.Answers.Single(x => x.QuestionId == questionId); answer.Score = request.Score; answer.Feedback = request.Feedback;
        answer.GradedBy = actor; answer.GradedAt = Now; a.Revision = Guid.NewGuid(); Audit(a.Participant.Session, actor, "GradeSelfPacedEssay");
        return new PracticeGradingDto(id, a.Revision, await GradeRowsWithImages(a, ct), await ScenarioView(a.ScenarioSnapshot, ct));
    }, ct);
    private async Task FinalizeSelfPacedDueAsync(CancellationToken ct)
    {
        if (selfPaced is null) { return; }
        foreach (var due in await maintenance.DueSelfPacedAsync(Now, ct))
        {
            if (WorkerUniversity is not null) { WorkerUniversity.UniversityId = due.UniversityId; }
            await using var transaction = await repository.BeginAsync(ct);
            var attempt = await Self.AttemptAsync(due.AttemptId, due.StudentId, true, true, ct);
            if (attempt is not null) { await ExpireSelfAttempt(attempt, ct); await repository.SaveAsync(ct); }
            if (transaction is not null) { await transaction.CommitAsync(ct); }
        }
    }
}
