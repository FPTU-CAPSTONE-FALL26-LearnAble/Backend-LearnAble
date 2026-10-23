using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Exams;
using LearnAble.BE.Services.Interfaces;
using System.Text.Json;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.DTOs;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
namespace LearnAble.BE.Services.Implementations;

public sealed partial class ExamAuthoringService(IExamAuthoringRepository repository, IExamObjectStorage storage,
    IOptions<S3ExamSettings> settings, ILogger<ExamAuthoringService> logger) : IExamAuthoringService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };
    public static string Tag(Guid id, uint value) => $"\"{id:N}-{value}\"";
    private static void Require(bool valid, string message, ExamError error = ExamError.InvalidRequest) { if (!valid) throw new ExamAuthoringException(error, message); }
    private static void Match(string? actual, string expected)
    { Require(actual is not null, "If-Match is required. Read the current resource ETag first.", ExamError.PreconditionRequired); Require(actual == expected, "Resource changed. Reload and retry.", ExamError.PreconditionFailed); }
    private Task<IExamTransaction?> Begin(CancellationToken ct) => repository.BeginTransactionAsync(ct);
    private async Task Save(CancellationToken ct)
    {
        try { await repository.SaveAsync(ct); }
        catch (ExamPersistenceException ex) { throw new ExamAuthoringException(ex.IsConcurrency ? ExamError.PreconditionFailed : ExamError.Conflict, ex.Message); }
    }
    private void Touch(ExamSubject e) => repository.Touch(e);
    private void Touch(ExamPaper e) => repository.Touch(e);
    private async Task<ExamSubject> Subject(Guid id, bool locked, CancellationToken ct) =>
        await repository.GetSubjectAsync(id, locked, ct) ?? throw new ExamAuthoringException(ExamError.NotFound, "Exam subject not found.");
    private async Task<ExamPaper> Paper(Guid id, bool locked, CancellationToken ct) =>
        await repository.GetPaperAsync(id, locked, ct) ?? throw new ExamAuthoringException(ExamError.NotFound, "Exam paper not found.");
    private static void Draft(ExamPaper e) => Require(e.Status == ExamPaperStatus.Draft && e.ExamSubject.Status != ExamSubjectStatus.Archived,
        "Only Draft papers in a non-archived exam can be edited. Create a new version for published content.", ExamError.Conflict);
    private void Audit(Guid actor, Guid university, string action, string type, Guid id, object? before, object? after)
        => repository.AddEntity(new AuditLog
        {
            ActorId = actor,
            Action = action,
            EntityType = type,
            EntityId = id,
            Changes = JsonSerializer.Serialize(new { universityId = university, before, after }, Json)
        });
    private static ExamTypeDto View(ExamType e) => new(e.Id, e.Code, e.Name, e.Description, e.IsActive);
    private static ExamSubjectDto View(ExamSubject e) => new(e.ExamSubjectId, e.SubjectId, e.ExamTypeId, e.SemesterId, e.CreatedBy,
        e.Name, e.Instructions, e.DurationMinutes, e.PassScore, e.ShuffleQuestions, e.ShuffleOptions, e.ScoringPolicy, e.CameraRequired,
        e.CameraUnavailablePolicy, e.RecordingRetentionDays, e.MaxAttempts, e.Status, e.FeedbackPolicy, e.ResultsReleasedAt, e.ResultsReleasedBy,
        e.CreatedAt, e.UpdatedAt, Tag(e.ExamSubjectId, e.RowVersion));
    private static FrozenQuestion Read(ExamQuestion e) => JsonSerializer.Deserialize<FrozenQuestion>(e.QuestionSnapshot, Json)
        ?? throw new ExamAuthoringException(ExamError.Conflict, "Invalid stored question snapshot.");
    private static ExamPaperDto View(ExamPaper e) => new(e.ExamPaperId, e.ExamSubjectId, e.PaperCode, e.Name, e.Version, e.Status, e.PublishedAt, e.CreatedAt,
        e.Questions.Sum(q => q.MaxScore), e.Questions.OrderBy(q => q.DisplayOrder).Select(q => new ExamQuestionDto(q.ExamQuestionId, q.QuestionId, q.DisplayOrder, q.MaxScore, Read(q))).ToList(), Tag(e.ExamPaperId, e.RowVersion));
    private static void Text(string value, int max, string field) => Require(!string.IsNullOrWhiteSpace(value) && value.Length <= max, $"{field} is required, maximum {max} characters.");
    private static void Score(decimal value, bool positive = true) => Require((positive ? value > 0 : value >= 0) && value <= 9999.99m && decimal.Round(value, 2) == value, "Score must have at most two decimal places and be in the permitted range (maximum 9999.99).");
    public async Task<IReadOnlyList<ExamTypeDto>> GetExamTypesAsync(bool includeInactive, CancellationToken ct) =>
        (await repository.GetTypesAsync(includeInactive, ct)).Select(View).ToList();
    public async Task<ExamTypeDto> GetExamTypeByIdAsync(Guid id, CancellationToken ct) => View(await repository.GetTypeAsync(id, ct)
        ?? throw new ExamAuthoringException(ExamError.NotFound, "Exam type not found."));
    public async Task<ExamTypeDto> SaveExamTypeAsync(Guid? id, ExamTypeRequest r, CancellationToken ct)
    {
        Text(r.Code, 40, "Code"); Text(r.Name, 250, "Name");
        var e = id.HasValue ? await repository.GetTypeAsync(id.Value, ct) ?? throw new ExamAuthoringException(ExamError.NotFound, "Exam type not found.") : new ExamType();
        var code = r.Code.Trim().ToUpperInvariant(); Require(!await repository.TypeCodeExistsAsync(code, e.Id, ct), "Exam type code already exists.", ExamError.Conflict);
        e.Code = code; e.Name = r.Name.Trim(); e.Description = r.Description; e.IsActive = r.IsActive;
        if (!id.HasValue) repository.AddEntity(e); await Save(ct); return View(e);
    }
    public async Task DeleteExamTypeAsync(Guid id, CancellationToken ct)
    {
        var e = await repository.GetTypeAsync(id, ct) ?? throw new ExamAuthoringException(ExamError.NotFound, "Exam type not found.");
        Require(!await repository.TypeIsUsedAsync(id, ct), "Exam type is in use. Deactivate it instead.", ExamError.Conflict);
        repository.RemoveEntity(e); await Save(ct);
    }
    public async Task<PagedResult<ExamSubjectDto>> GetExamSubjectsAsync(ExamListQuery r, CancellationToken ct)
    {
        ExamSubjectStatus? status = null;
        if (r.Status is not null)
        {
            Require(Enum.TryParse<ExamSubjectStatus>(r.Status, true, out var parsed) && Enum.IsDefined(parsed), "Invalid exam subject status.");
            status = parsed;
        }
        var result = await repository.GetSubjectsAsync(new(r.SubjectId, r.SemesterId, r.ExamTypeId, r.Search, status, r.PageNumber, r.PageSize), ct);
        return new() { Items = result.Items.Select(View).ToList(), PageNumber = r.PageNumber, PageSize = r.PageSize, TotalCount = result.TotalCount };
    }

    public async Task<ExamSubjectDto> GetExamSubjectByIdAsync(Guid id, CancellationToken ct) => View(await Subject(id, false, ct));
    private async Task<Subject> ValidateSubject(ExamSubjectRequest r, CancellationToken ct)
    {
        Text(r.Name, 250, "Name"); Require(r.DurationMinutes is > 0 and <= 1440, "Duration must be 1-1440 minutes."); Score(r.PassScore, false);
        Require(Enum.IsDefined(r.ScoringPolicy), "Invalid scoring policy.");
        var subject = await repository.GetBankSubjectAsync(r.SubjectId, ct) ?? throw new ExamAuthoringException(ExamError.NotFound, "Subject not found.");
        Require(subject.IsActive, "Subject is inactive.", ExamError.Conflict);
        Require(await repository.SemesterBelongsToUniversityAsync(r.SemesterId, subject.UniversityId, ct), "Semester must belong to the subject university.");
        Require(await repository.TypeIsActiveAsync(r.ExamTypeId, ct), "Select an active exam type."); return subject;
    }
    private static void Apply(ExamSubject e, ExamSubjectRequest r)
    { e.SubjectId = r.SubjectId; e.ExamTypeId = r.ExamTypeId; e.SemesterId = r.SemesterId; e.Name = r.Name.Trim(); e.Instructions = r.Instructions; e.DurationMinutes = r.DurationMinutes; e.PassScore = r.PassScore; e.ShuffleQuestions = r.ShuffleQuestions; e.ShuffleOptions = r.ShuffleOptions; e.ScoringPolicy = r.ScoringPolicy; }
    public async Task<ExamSubjectDto> CreateExamSubjectAsync(ExamSubjectRequest r, Guid actor, CancellationToken ct)
    {
        var subject = await ValidateSubject(r, ct); var e = new ExamSubject { CreatedBy = actor }; Apply(e, r); repository.AddEntity(e);
        Audit(actor, subject.UniversityId, "Create", "ExamSubject", e.ExamSubjectId, null, View(e)); await Save(ct); return View(e);
    }
    public async Task<ExamSubjectDto> UpdateExamSubjectAsync(Guid id, ExamSubjectRequest r, string? tag, Guid actor, CancellationToken ct)
    {
        await using var tx = await Begin(ct); var e = await Subject(id, true, ct); Match(tag, Tag(id, e.RowVersion));
        Require(e.Status == ExamSubjectStatus.Draft && !await repository.HasPublishedPapersAsync(id, ct), "Published exam settings are immutable. Create a new exam for different settings.", ExamError.Conflict);
        var subject = await ValidateSubject(r, ct); Require(subject.UniversityId == e.Subject.UniversityId, "An exam cannot change university.");
        Require(e.SubjectId == r.SubjectId || !await repository.HasSelectedQuestionsAsync(id, ct), "Remove selected questions before changing subject.", ExamError.Conflict);
        var before = View(e); Apply(e, r); Touch(e); Audit(actor, subject.UniversityId, "Update", "ExamSubject", id, before, View(e)); await Save(ct); if (tx != null) await tx.CommitAsync(ct); return View(e);
    }
    public async Task DeleteExamSubjectAsync(Guid id, string? tag, Guid actor, CancellationToken ct)
    {
        await using var tx = await Begin(ct); var e = await Subject(id, true, ct); Match(tag, Tag(id, e.RowVersion));
        Require(e.Status == ExamSubjectStatus.Draft && !await repository.HasPapersAsync(id, ct), "Only an empty Draft exam can be deleted. Remove its draft papers first.", ExamError.Conflict);
        Audit(actor, e.Subject.UniversityId, "Delete", "ExamSubject", id, View(e), null); repository.RemoveEntity(e); await Save(ct); if (tx != null) await tx.CommitAsync(ct);
    }
    public async Task<ExamSubjectDto> ArchiveExamSubjectAsync(Guid id, string? tag, Guid actor, CancellationToken ct)
    {
        await using var tx = await Begin(ct); var e = await Subject(id, true, ct); Match(tag, Tag(id, e.RowVersion)); var before = View(e); e.Status = ExamSubjectStatus.Archived; Touch(e);
        Audit(actor, e.Subject.UniversityId, "Archive", "ExamSubject", id, before, View(e)); await Save(ct); if (tx != null) await tx.CommitAsync(ct); return View(e);
    }
    public async Task<IReadOnlyList<ExamPaperDto>> GetExamPapersAsync(Guid parent, CancellationToken ct)
    { await Subject(parent, false, ct); return (await repository.GetPapersAsync(parent, ct)).Select(View).ToList(); }
    public async Task<ExamPaperDto> GetExamPaperByIdAsync(Guid id, CancellationToken ct) => View(await Paper(id, false, ct));
    public async Task<ExamPaperDto> CreateExamPaperAsync(Guid parent, ExamPaperRequest r, Guid actor, CancellationToken ct)
    {
        Text(r.PaperCode, 40, "PaperCode"); Text(r.Name, 250, "Name"); await using var tx = await Begin(ct); var e = await Subject(parent, true, ct);
        Require(e.Status != ExamSubjectStatus.Archived, "Exam is archived.", ExamError.Conflict); var code = r.PaperCode.Trim().ToUpperInvariant();
        Require(!await repository.PaperCodeExistsAsync(parent, code, null, null, ct), "Paper code exists. Create a version instead.", ExamError.Conflict);
        var p = new ExamPaper { ExamSubjectId = parent, PaperCode = code, Name = r.Name.Trim() }; repository.AddEntity(p); Touch(e);
        Audit(actor, e.Subject.UniversityId, "Create", "ExamPaper", p.ExamPaperId, null, View(p)); await Save(ct); if (tx != null) await tx.CommitAsync(ct); return View(p);
    }
    public async Task<ExamPaperDto> UpdateExamPaperAsync(Guid id, ExamPaperRequest r, string? tag, Guid actor, CancellationToken ct)
    {
        Text(r.PaperCode, 40, "PaperCode"); Text(r.Name, 250, "Name"); await using var tx = await Begin(ct); var e = await Paper(id, true, ct); Match(tag, Tag(id, e.RowVersion)); Draft(e);
        var code = r.PaperCode.Trim().ToUpperInvariant(); Require(e.PaperCode == code || e.Version == 1, "Versioned paper codes are immutable.", ExamError.Conflict);
        Require(!await repository.PaperCodeExistsAsync(e.ExamSubjectId, code, id, e.PaperCode == code ? e.Version : null, ct), "Paper code/version already exists.", ExamError.Conflict);
        var before = View(e); e.PaperCode = code; e.Name = r.Name.Trim(); Touch(e); Audit(actor, e.ExamSubject.Subject.UniversityId, "Update", "ExamPaper", id, before, View(e)); await Save(ct); if (tx != null) await tx.CommitAsync(ct); return View(e);
    }
}
