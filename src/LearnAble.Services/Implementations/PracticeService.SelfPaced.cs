using System.Text.Json;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Questions;
using P = LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Services.Implementations;

public sealed partial class PracticeService
{
    private IPracticeSelfPacedRepository Self => selfPaced ?? throw new InvalidOperationException("SelfPaced repository is not registered.");
    private static void ValidateActivity(string name, int? duration, string scope)
    {
        Require(!string.IsNullOrWhiteSpace(name) && name.Length <= 250 && (duration is null || duration is >= 1 and <= 1440) && scope is "Curriculum" or "University",
            "Use a name, duration null or 1..1440 minutes, and Curriculum or University access scope.", ExamError.InvalidRequest);
    }
    private async Task<PracticeSession> OwnedActivity(Guid id, Guid actor, CancellationToken ct)
    {
        var activity = await Self.ActivityAsync(id, ct);
        Require(activity is not null && activity.ExamPaper.ExamSubject.CreatedBy == actor && activity.ExamPaper.ExamSubject.Subject.UniversityId == access.UniversityId,
            "Practice activity not found.", ExamError.NotFound);
        return activity!;
    }
    private static PracticeActivityDto ActivityView(PracticeSession s, bool eligible, Guid? active)
    {
        var questions = Frozen(s.SnapshotJson);
        return new(s.PracticeSessionId, s.ExamPaperId, s.ExamPaper.ExamSubject.SubjectId, s.ExamPaper.ExamSubject.Subject.SubjectCode,
            s.Name, s.Status, s.DurationMinutes, s.AccessScope, s.ShowAnswers, questions.Count, questions.Sum(q => q.MaxScore), s.Revision,
            eligible && active is null, active is not null ? "ACTIVE_ATTEMPT_EXISTS" : eligible ? null : s.Status != "Published" ? "NOT_PUBLISHED" : "ACCESS_NOT_ALLOWED", active);
    }
    private static void ValidatePracticePaper(ExamPaper paper, Guid owner, Guid? university)
    {
        var exam = paper.ExamSubject;
        Require(exam.CreatedBy == owner && exam.Subject.UniversityId == university, "Practice paper not found.", ExamError.NotFound);
        Require(exam.Purpose == "Practice" && !exam.RequiresSealing && !exam.CameraRequired && paper.Status == P.ExamPaperStatus.Published && exam.Status != P.ExamSubjectStatus.Archived,
            "Select a published Practice paper owned by this Lecturer.");
    }
    public async Task<PracticeActivityDto> CreateActivityAsync(PracticeActivityRequest request, CancellationToken ct)
    {
        var actor = await Actor(false, ct); ValidateActivity(request.Name, request.DurationMinutes, request.AccessScope);
        var paper = await repository.PaperAsync(request.ExamPaperId, ct) ?? throw new ExamAuthoringException(ExamError.NotFound, "Practice paper not found.");
        ValidatePracticePaper(paper, actor, access.UniversityId);
        var questions = paper.Questions.OrderBy(q => q.DisplayOrder).Select((q, i) => new PracticeFrozenQuestion(q.ExamQuestionId, i + 1, q.MaxScore,
            JsonSerializer.Deserialize<FrozenQuestion>(q.QuestionSnapshot, Json)!)).ToList();
        Require(questions.Count is > 0 and <= 100 && questions.All(q => q.Snapshot is not null && q.Snapshot.Purpose == Enums.QuestionPurpose.Practice && ExamImageRules.Valid(q.Snapshot)) &&
            questions.Sum(q => q.MaxScore) >= paper.ExamSubject.PassScore, "Invalid practice questions.");
        var activity = new PracticeSession
        {
            Mode = "SelfPaced",
            ExamPaperId = paper.ExamPaperId,
            ExamPaper = paper,
            Name = request.Name.Trim(),
            DurationMinutes = request.DurationMinutes,
            ShowAnswers = request.ShowAnswers,
            AccessScope = request.AccessScope,
            PassScore = paper.ExamSubject.PassScore,
            SnapshotJson = JsonSerializer.Serialize(questions, Json),
            ScenarioSnapshot = paper.ScenarioSnapshot,
            PreserveQuestionOrder = paper.PreserveQuestionOrder
        };
        repository.Add(activity); Audit(activity, actor, "CreateSelfPacedPractice"); await repository.SaveAsync(ct);
        return ActivityView(activity, false, null);
    }
    public async Task<PracticeActivityDto> UpdateActivityAsync(Guid id, PracticeActivityUpdate request, CancellationToken ct)
    {
        var actor = await Actor(false, ct); ValidateActivity(request.Name, request.DurationMinutes, request.AccessScope);
        await using var transaction = await repository.BeginAsync(ct); await Self.LockActivityAsync(id, true, ct);
        var activity = await OwnedActivity(id, actor, ct); Revision(request.ExpectedRevision, activity.Revision);
        Require(activity.Status != "Published", "Unpublish the activity before editing.");
        if (await Self.HasAttemptsAsync(id, ct))
        { Require(activity.DurationMinutes == request.DurationMinutes && activity.ShowAnswers == request.ShowAnswers && activity.AccessScope == request.AccessScope, "Started activity settings are immutable. Create a new activity for different settings."); }
        activity.Name = request.Name.Trim(); activity.DurationMinutes = request.DurationMinutes; activity.ShowAnswers = request.ShowAnswers; activity.AccessScope = request.AccessScope;
        activity.Revision = Guid.NewGuid(); Audit(activity, actor, "UpdateSelfPacedPractice"); await repository.SaveAsync(ct);
        if (transaction is not null) { await transaction.CommitAsync(ct); }
        return ActivityView(activity, false, null);
    }
    public async Task<PracticeActivityDto> PublishActivityAsync(Guid id, PracticeTransitionRequest request, bool publish, CancellationToken ct)
    {
        var actor = await Actor(false, ct);
        await using var transaction = await repository.BeginAsync(ct); await Self.LockActivityAsync(id, true, ct);
        var activity = await OwnedActivity(id, actor, ct); Revision(request.ExpectedRevision, activity.Revision);
        if (publish) { ValidatePracticePaper(activity.ExamPaper, actor, access.UniversityId); Require(activity.Status is "Draft" or "Unpublished", "Activity is already published."); }
        else { Require(activity.Status == "Published", "Only a Published activity can be unpublished."); }
        activity.Status = publish ? "Published" : "Unpublished"; activity.Revision = Guid.NewGuid();
        Audit(activity, actor, publish ? "PublishSelfPacedPractice" : "UnpublishSelfPacedPractice"); await repository.SaveAsync(ct);
        if (transaction is not null) { await transaction.CommitAsync(ct); }
        return ActivityView(activity, false, null);
    }
    public async Task<PagedResult<PracticeActivityDto>> ActivitiesAsync(bool student, PracticeActivityQuery query, CancellationToken ct)
    {
        var actor = await Actor(student, ct); ValidateActivityQuery(query);
        var page = await Self.ActivitiesAsync(access.UniversityId!.Value, actor, student, query.Search, query.SubjectId, query.Page, query.PageSize, ct);
        var active = student ? await Self.ActiveIdsAsync(page.Items.Select(s => s.PracticeSessionId).ToList(), actor, Now, ct) : new();
        return new()
        {
            PageNumber = query.Page,
            PageSize = query.PageSize,
            TotalCount = page.TotalCount,
            Items = page.Items.Select(s => ActivityView(s, student, active.GetValueOrDefault(s.PracticeSessionId) is var id && id != Guid.Empty ? id : null)).ToList()
        };
    }
    public async Task<PracticeActivityDto> ActivityAsync(Guid id, bool student, CancellationToken ct)
    {
        var actor = await Actor(student, ct);
        if (!student) { return ActivityView(await OwnedActivity(id, actor, ct), false, null); }
        var activity = await Self.ActivityAsync(id, ct);
        Require(activity is not null && activity.ExamPaper.ExamSubject.Subject.UniversityId == access.UniversityId, "Activity not found.", ExamError.NotFound);
        var eligible = await Self.EligibleAsync(id, actor, ct);
        Require(eligible || await Self.ParticipantAsync(id, actor, ct) is not null, "Activity not found.", ExamError.NotFound);
        var active = await Self.ActiveIdsAsync([id], actor, Now, ct);
        return ActivityView(activity!, eligible, active.TryGetValue(id, out var attemptId) ? attemptId : null);
    }
    private static void ValidateActivityQuery(PracticeActivityQuery query) => Require(query.Page > 0 && query.PageSize is >= 1 and <= 100 && query.Search?.Length is not > 250,
        "Invalid pagination or search.", ExamError.InvalidRequest);
}
