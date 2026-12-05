using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using System.Text.Json;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Implementations;
public sealed partial class ExamAuthoringService : IExamAuthoringService
{
    private readonly IExamAuthoringRepository _repository;
    private readonly IExamObjectStorage _storage;
    private readonly IQuestionRepository _questions;
    private readonly IExamSnapshotService _snapshots;
    private readonly IUniversityAccessContext? _access;
    private readonly IExamPaperScenarioService? _scenario;
    private void RequireLecturerAuthor()
    {
        if (_access is not null && _access.Role != "Lecturer")
            throw new AccessDeniedException("Only Lecturers can author exams. Examiners use handed-over sealed versions.");
    }

    private void AuthorizeOwner(Guid owner)
    {
        if (_access is not null && (_access.UserId != owner || _access.Role is not ("Lecturer" or "Examiner")))
        {
            throw new ExamAuthoringException(ExamError.NotFound, "Exam not found.");
        }
    }

    public ExamAuthoringService(
        IExamAuthoringRepository repository,
        IExamObjectStorage storage,
        IQuestionRepository questions,
        IExamSnapshotService snapshots,
        IUniversityAccessContext? access = null,
        IExamPaperScenarioService? scenario = null
    )
    {
        _repository = repository;
        _storage = storage;
        _questions = questions;
        _snapshots = snapshots;
        _access = access;
        _scenario = scenario;
    }

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters =
        {
            new System.Text.Json.Serialization.JsonStringEnumConverter()
        }
    };
    private static void Require(bool valid, string message, ExamError error = ExamError.InvalidRequest)
    {
        if (!valid)
        {
            throw new ExamAuthoringException(error, message);
        }
    }

    private static void EnsureRevision(uint? expected, uint actual)
    {
        Require(expected.HasValue, "A resource revision is required.", ExamError.PreconditionRequired);
        Require(expected == actual, "Resource changed. Reload and retry.", ExamError.PreconditionFailed);
    }

    private Task<IRepositoryTransaction?> BeginTransactionAsync(CancellationToken cancellationToken)
    {
        return _repository.BeginTransactionAsync(cancellationToken);
    }

    private async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _repository.SaveAsync(cancellationToken);
        }
        catch (ExamPersistenceException ex)
        {
            throw new ExamAuthoringException(ex.IsConcurrency ? ExamError.PreconditionFailed : ExamError.Conflict, ex.Message);
        }
    }

    private void Touch(ExamSubject entity)
    {
        _repository.Touch(entity);
    }

    private void Touch(ExamPaper entity)
    {
        _repository.Touch(entity);
    }

    private async Task<ExamSubject> GetSubjectAsync(Guid id, bool locked, CancellationToken cancellationToken)
    {
        var subject = await _repository.GetSubjectAsync(id, locked, cancellationToken) ?? throw new ExamAuthoringException(ExamError.NotFound, "Exam subject not found.");
        AuthorizeOwner(subject.CreatedBy);
        return subject;
    }

    private async Task<ExamPaper> GetPaperAsync(Guid id, bool locked, CancellationToken cancellationToken)
    {
        var paper = await _repository.GetPaperAsync(id, locked, cancellationToken) ?? throw new ExamAuthoringException(ExamError.NotFound, "Exam paper not found.");
        AuthorizeOwner(paper.ExamSubject.CreatedBy);
        Require(!paper.ExamSubject.RequiresSealing || paper.PublishedAt is null, "Use the immutable version endpoint for a sealed paper.", ExamError.Conflict);
        return paper;
    }

    private static void EnsurePaperIsEditable(ExamPaper entity)
    {
        Require(entity.Status == ExamPaperStatus.Draft && entity.ExamSubject.Status != ExamSubjectStatus.Archived, "Only Draft papers in a non-archived exam can be edited. Create a new version for published content.", ExamError.Conflict);
    }

    private void AddAuditEntry(
        Guid actor,
        Guid university,
        string action,
        string type,
        Guid id,
        object? before,
        object? after
    )
    {
        _repository.AddAudit(new AuditLog { ActorId = actor, Action = action, EntityType = type, EntityId = id, Changes = JsonSerializer.Serialize(new { universityId = university, entityId = id }, Json) });
    }

    private static ExamTypeDto MapToDto(ExamType entity)
    {
        return new(
            entity.ExamTypeId,
            entity.Code,
            entity.Name,
            entity.Description,
            entity.IsActive,
            entity.UniversityId
        );
    }

    private static ExamSubjectDto MapToDto(ExamSubject entity)
    {
        return new(
            entity.ExamSubjectId,
            entity.SubjectId,
            entity.ExamTypeId,
            entity.SemesterId,
            entity.CreatedBy,
            entity.Name,
            entity.Instructions,
            entity.DurationMinutes,
            entity.PassScore,
            entity.ShuffleQuestions,
            entity.ShuffleOptions,
            LearnAble.BE.Services.Mappings.EnumMapping.ToContract(entity.ScoringPolicy),
            entity.CameraRequired,
            LearnAble.BE.Services.Mappings.EnumMapping.ToContract(entity.CameraUnavailablePolicy),
            entity.RecordingRetentionDays,
            entity.MaxAttempts,
            LearnAble.BE.Services.Mappings.EnumMapping.ToContract(entity.Status),
            entity.ResultsReleasedAt,
            entity.ResultsReleasedBy,
            entity.CreatedAt,
            entity.UpdatedAt,
            entity.RowVersion,
            entity.RequiresSealing,
            entity.Purpose
        );
    }

    private static FrozenQuestion ReadSnapshot(ExamQuestion entity)
    {
        return JsonSerializer.Deserialize<FrozenQuestion>(entity.QuestionSnapshot, Json) ?? throw new ExamAuthoringException(ExamError.Conflict, "Invalid stored question snapshot.");
    }

    private static ExamPaperDto MapToDto(ExamPaper entity)
    {
        return new(
            entity.ExamPaperId,
            entity.ExamSubjectId,
            entity.PaperCode,
            entity.Name,
            entity.Version,
            LearnAble.BE.Services.Mappings.EnumMapping.ToContract(entity.Status),
            entity.PublishedAt,
            entity.CreatedAt,
            entity.Questions.Sum(q => q.MaxScore),
            entity.Questions.OrderBy(q => q.DisplayOrder).Select(q => new ExamQuestionDto(q.ExamQuestionId, q.QuestionId, q.DisplayOrder, q.MaxScore, ReadSnapshot(q))).ToList(),
            entity.RowVersion, entity.Scenario, entity.Instructions, entity.PreserveQuestionOrder
        );
    }

    private static void ValidateText(string value, int max, string field)
    {
        Require(!string.IsNullOrWhiteSpace(value) && value.Length <= max, $"{field} is required, maximum {max} characters.");
    }

    private static void ValidateScore(decimal value, bool positive = true)
    {
        Require((positive ? value > 0 : value >= 0) && value <= 9999.99m && decimal.Round(value, 2) == value, "Score must have at most two decimal places and be in the permitted range (maximum 9999.99).");
    }

    public async Task<PagedResult<ExamSubjectDto>> GetExamSubjectsAsync(ExamListQuery request, CancellationToken cancellationToken)
    {
        ExamSubjectStatus? status = null;
        if (request.Status is not null)
        {
            Require(Enum.TryParse<ExamSubjectStatus>(request.Status, true, out var parsed) && Enum.IsDefined(parsed), "Invalid exam subject status.");
            status = parsed;
        }

        var result = await _repository.GetSubjectsAsync(new(
            request.SubjectId,
            request.SemesterId,
            request.ExamTypeId,
            request.Search,
            status,
            request.PageNumber,
            request.PageSize
        ), cancellationToken);
        return new()
        {
            Items = result.Items.Select(MapToDto).ToList(),
            PageNumber = request.PageNumber,
            PageSize = request.PageSize,
            TotalCount = result.TotalCount
        };
    }

    public async Task<ExamSubjectDto> GetExamSubjectByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        return MapToDto(await GetSubjectAsync(id, false, cancellationToken));
    }

    private async Task<Subject> ValidateSubject(ExamSubjectRequest request, CancellationToken cancellationToken)
    {
        ValidateText(request.Name, 250, "Name");
        Require(request.DurationMinutes is> 0 and <= 1440, "Duration must be 1-1440 minutes.");
        ValidateScore(request.PassScore, false);
        Require(Enum.IsDefined(request.ScoringPolicy), "Invalid scoring policy.");
        Require(Enum.IsDefined(request.CameraUnavailablePolicy), "Invalid camera unavailable policy.");
        var subject = await _repository.GetBankSubjectAsync(request.SubjectId, cancellationToken) ?? throw new ExamAuthoringException(ExamError.NotFound, "Subject not found.");
        Require(subject.IsActive, "Subject is inactive.", ExamError.Conflict);
        Require(await _repository.SemesterBelongsToUniversityAsync(request.SemesterId, subject.UniversityId, cancellationToken), "Semester must belong to the subject university.");
        Require(await _repository.TypeIsActiveAsync(request.ExamTypeId, cancellationToken), "Select an active exam type.");
        return subject;
    }

    private static void Apply(ExamSubject entity, ExamSubjectRequest request)
    {
        entity.SubjectId = request.SubjectId;
        entity.ExamTypeId = request.ExamTypeId;
        entity.SemesterId = request.SemesterId;
        entity.Name = request.Name.Trim();
        entity.Instructions = request.Instructions;
        entity.DurationMinutes = request.DurationMinutes;
        entity.PassScore = request.PassScore;
        entity.ShuffleQuestions = request.ShuffleQuestions;
        entity.ShuffleOptions = request.ShuffleOptions;
        entity.ScoringPolicy = LearnAble.BE.Services.Mappings.EnumMapping.ToPersistence(request.ScoringPolicy);
        entity.CameraRequired = request.CameraRequired;
        entity.CameraUnavailablePolicy = LearnAble.BE.Services.Mappings.EnumMapping.ToPersistence(request.CameraUnavailablePolicy);
    }

    public async Task<ExamSubjectDto> CreateExamSubjectAsync(ExamSubjectRequest request, Guid actor, CancellationToken cancellationToken)
    {
        RequireLecturerAuthor();
        AuthorizeOwner(actor);
        Require(request.Purpose is "Practice" or "Official", "Purpose must be Practice or Official.");
        Require(request.Purpose != "Practice" || !request.CameraRequired, "Practice does not require camera invigilation.");
        var subject = await ValidateSubject(request, cancellationToken);
        var entity = new ExamSubject
        {
            CreatedBy = actor,
            Purpose = _access is null ? "Legacy" : request.Purpose,
            RequiresSealing = _access is not null && request.Purpose == "Official"
        };
        Apply(entity, request);
        _repository.AddSubject(entity);
        AddAuditEntry(actor, subject.UniversityId, "Create", "ExamSubject", entity.ExamSubjectId, null, MapToDto(entity));
        await SaveChangesAsync(cancellationToken);
        return MapToDto(entity);
    }

    public async Task<ExamSubjectDto> UpdateExamSubjectAsync(
        Guid id,
        ExamSubjectRequest request,
        uint? expectedRevision,
        Guid actor,
        CancellationToken cancellationToken
    )
    {
        RequireLecturerAuthor();
        await using var transaction = await BeginTransactionAsync(cancellationToken);
        var entity = await GetSubjectAsync(id, true, cancellationToken);
        EnsureRevision(expectedRevision, entity.RowVersion);
        Require(!await _repository.HasSchedulesAsync(id, cancellationToken), "Exam is referenced by a schedule and cannot be changed or removed.", ExamError.Conflict);
        Require(entity.Purpose != "Practice" || !request.CameraRequired, "Practice does not require camera invigilation.");
        Require(entity.Purpose == "Legacy" || entity.Purpose == request.Purpose, "Exam purpose cannot be changed.", ExamError.Conflict);
        Require(entity.Status == ExamSubjectStatus.Draft && !await _repository.HasPublishedPapersAsync(id, cancellationToken), "Published exam settings are immutable. Create a new exam for different settings.", ExamError.Conflict);
        var subject = await ValidateSubject(request, cancellationToken);
        Require(subject.UniversityId == entity.Subject.UniversityId, "An exam cannot change university.");
        Require(entity.SubjectId == request.SubjectId || !await _repository.HasSelectedQuestionsAsync(id, cancellationToken), "Remove selected questions before changing subject.", ExamError.Conflict);
        Require(entity.ExamTypeId == request.ExamTypeId || !await _repository.HasSelectedQuestionsAsync(id, cancellationToken), "Remove selected questions before changing the exam type.", ExamError.Conflict);
        var before = MapToDto(entity);
        Apply(entity, request);
        Touch(entity);
        AddAuditEntry(actor, subject.UniversityId, "Update", "ExamSubject", id, before, MapToDto(entity));
        await SaveChangesAsync(cancellationToken);
        if (transaction != null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return MapToDto(entity);
    }

    public async Task DeleteExamSubjectAsync(
        Guid id,
        uint? expectedRevision,
        Guid actor,
        CancellationToken cancellationToken
    )
    {
        RequireLecturerAuthor();
        await using var transaction = await BeginTransactionAsync(cancellationToken);
        var entity = await GetSubjectAsync(id, true, cancellationToken);
        EnsureRevision(expectedRevision, entity.RowVersion);
        Require(!await _repository.HasSchedulesAsync(id, cancellationToken), "Exam is referenced by a schedule and cannot be changed or removed.", ExamError.Conflict);
        Require(entity.Status == ExamSubjectStatus.Draft && !await _repository.HasPapersAsync(id, cancellationToken), "Only an empty Draft exam can be deleted. Remove its draft papers first.", ExamError.Conflict);
        AddAuditEntry(actor, entity.Subject.UniversityId, "Delete", "ExamSubject", id, MapToDto(entity), null);
        _repository.RemoveSubject(entity);
        await SaveChangesAsync(cancellationToken);
        if (transaction != null)
        {
            await transaction.CommitAsync(cancellationToken);
        }
    }

    public async Task<ExamSubjectDto> ArchiveExamSubjectAsync(
        Guid id,
        uint? expectedRevision,
        Guid actor,
        CancellationToken cancellationToken
    )
    {
        RequireLecturerAuthor();
        await using var transaction = await BeginTransactionAsync(cancellationToken);
        var entity = await GetSubjectAsync(id, true, cancellationToken);
        EnsureRevision(expectedRevision, entity.RowVersion);
        Require(!await _repository.HasSchedulesAsync(id, cancellationToken), "Exam is referenced by a schedule and cannot be changed or removed.", ExamError.Conflict);
        var before = MapToDto(entity);
        entity.Status = ExamSubjectStatus.Archived;
        Touch(entity);
        AddAuditEntry(actor, entity.Subject.UniversityId, "Archive", "ExamSubject", id, before, MapToDto(entity));
        await SaveChangesAsync(cancellationToken);
        if (transaction != null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return MapToDto(entity);
    }

    public async Task<IReadOnlyList<ExamPaperDto>> GetExamPapersAsync(Guid parent, CancellationToken cancellationToken)
    {
        await GetSubjectAsync(parent, false, cancellationToken);
        return (await _repository.GetPapersAsync(parent, cancellationToken)).Where(p => !p.ExamSubject.RequiresSealing || p.PublishedAt is null).Select(MapToDto).ToList();
    }

    public async Task<ExamPaperDto> GetExamPaperByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        return MapToDto(await GetPaperAsync(id, false, cancellationToken));
    }

    public async Task<ExamPaperDto> CreateExamPaperAsync(
        Guid parent,
        ExamPaperRequest request,
        Guid actor,
        CancellationToken cancellationToken
    )
    {
        RequireLecturerAuthor();
        ValidateText(request.PaperCode, 40, "PaperCode");
        ValidateText(request.Name, 250, "Name");
        await using var transaction = await BeginTransactionAsync(cancellationToken);
        var entity = await GetSubjectAsync(parent, true, cancellationToken);
        Require(entity.Status != ExamSubjectStatus.Archived, "Exam is archived.", ExamError.Conflict);
        var code = request.PaperCode.Trim().ToUpperInvariant();
        Require(!await _repository.PaperCodeExistsAsync(parent, code, null, null, cancellationToken), "Paper code exists. Create a version instead.", ExamError.Conflict);
        var p = new ExamPaper
        {
            ExamSubjectId = parent,
            PaperCode = code,
            Name = request.Name.Trim(),
            Scenario = request.Scenario,
            Instructions = request.Instructions,
            PreserveQuestionOrder = request.PreserveQuestionOrder ?? false
        };
        _repository.AddPaper(p);
        if (_scenario is not null) { await _scenario.QueueAsync(p, cancellationToken); }
        Touch(entity);
        AddAuditEntry(actor, entity.Subject.UniversityId, "Create", "ExamPaper", p.ExamPaperId, null, MapToDto(p));
        await SaveChangesAsync(cancellationToken);
        if (transaction != null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return MapToDto(p);
    }

    public async Task<ExamPaperDto> UpdateExamPaperAsync(
        Guid id,
        ExamPaperRequest request,
        uint? expectedRevision,
        Guid actor,
        CancellationToken cancellationToken
    )
    {
        RequireLecturerAuthor();
        ValidateText(request.PaperCode, 40, "PaperCode");
        ValidateText(request.Name, 250, "Name");
        await using var transaction = await BeginTransactionAsync(cancellationToken);
        var entity = await GetPaperAsync(id, true, cancellationToken);
        EnsureRevision(expectedRevision, entity.RowVersion);
        EnsurePaperIsEditable(entity);
        var code = request.PaperCode.Trim().ToUpperInvariant();
        Require(entity.PaperCode == code || entity.Version == 1, "Versioned paper codes are immutable.", ExamError.Conflict);
        Require(!await _repository.PaperCodeExistsAsync(entity.ExamSubjectId, code, id, entity.PaperCode == code ? entity.Version : null, cancellationToken), "Paper code/version already exists.", ExamError.Conflict);
        var before = MapToDto(entity);
        entity.PaperCode = code;
        entity.Name = request.Name.Trim();
        entity.Scenario = request.Scenario ?? entity.Scenario; entity.Instructions = request.Instructions ?? entity.Instructions; entity.PreserveQuestionOrder = request.PreserveQuestionOrder ?? entity.PreserveQuestionOrder;
        if (_scenario is not null) { await _scenario.QueueAsync(entity, cancellationToken); }
        Touch(entity);
        AddAuditEntry(actor, entity.ExamSubject.Subject.UniversityId, "Update", "ExamPaper", id, before, MapToDto(entity));
        await SaveChangesAsync(cancellationToken);
        if (transaction != null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return MapToDto(entity);
    }
}
