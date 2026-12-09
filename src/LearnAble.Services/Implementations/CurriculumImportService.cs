using System.Text.Json;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.Curriculums.Import;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Implementations;

public sealed class CurriculumImportService(ICurriculumImportRepository repository, IUniversityAccessContext access) : ICurriculumImportService
{
    public async Task<CurriculumImportResult> ExecuteAsync(string fileName, Stream file, bool import, CancellationToken ct)
    {
        await using var transaction = import ? await repository.BeginAsync(ct) : null;
        var actor = access.UserId.HasValue ? await repository.GetActorAsync(access.UserId.Value, ct) : null;
        if (actor is null || actor.Role != UserRole.Staff || actor.Status != UserStatus.Active ||
            actor.UniversityId is null || actor.UniversityId != access.UniversityId)
            throw new AccessDeniedException("Only Staff can import curriculums for their university.");
        var document = await CurriculumImportWorkbook.ReadAsync(fileName, file, ct);
        var errors = document.Errors.ToList();
        var majors = await repository.GetMajorsAsync(actor.UniversityId.Value, ct);
        var subjects = await repository.GetSubjectsAsync(actor.UniversityId.Value, ct);
        var existing = (await repository.ExistingCodesAsync(document.Curriculums.Select(c => c.Code.ToUpperInvariant()).Distinct().ToArray(), ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var codes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in document.Curriculums)
        {
            if (!codes.Add(row.Code)) Error("Curriculums", row.Row, "Code", "DUPLICATE_CODE", "Curriculum code appears more than once in the workbook.");
            if (existing.Contains(row.Code)) Error("Curriculums", row.Row, "Code", "CODE_EXISTS", "Curriculum code is already in use.");
            if (majors.Count(m => m.MajorCode.Equals(row.MajorCode, StringComparison.OrdinalIgnoreCase) && m.IsActive && m.Department.IsActive) != 1)
                Error("Curriculums", row.Row, "Major code", "MAJOR_NOT_FOUND", "An active major in your university is required.");
        }
        var pairs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in document.Mappings)
        {
            if (!codes.Contains(row.CurriculumCode)) Error("Subject mapping", row.Row, "Curriculum code", "CURRICULUM_NOT_FOUND", "Curriculum code does not appear in the Curriculums sheet.");
            if (subjects.Count(s => s.SubjectCode.Equals(row.SubjectCode, StringComparison.OrdinalIgnoreCase) && s.IsActive) != 1)
                Error("Subject mapping", row.Row, "Subject code", "SUBJECT_NOT_FOUND", "An active subject in your university is required.");
            if (!pairs.Add(row.CurriculumCode + "\0" + row.SubjectCode)) Error("Subject mapping", row.Row, "Subject code", "DUPLICATE_MAPPING", "This curriculum and subject pair appears more than once.");
        }
        var result = document with { IsValid = errors.Count == 0, Errors = errors };
        if (!result.IsValid || !import) return result;
        var entities = document.Curriculums.Select(row => new Curriculum
        {
            CurriculumCode = row.Code, CurriculumName = row.Name, Version = row.Version, IntakeYear = row.IntakeYear,
            EffectiveFrom = row.EffectiveFrom, EffectiveTo = row.EffectiveTo, SubjectsRevision = Guid.NewGuid(),
            MajorId = majors.Single(m => m.MajorCode.Equals(row.MajorCode, StringComparison.OrdinalIgnoreCase)).MajorId
        }).ToList();
        var mappings = document.Mappings.Select(row => new CurriculumSubject
        {
            CurriculumId = entities.Single(c => c.CurriculumCode.Equals(row.CurriculumCode, StringComparison.OrdinalIgnoreCase)).CurriculumId,
            SubjectId = subjects.Single(s => s.SubjectCode.Equals(row.SubjectCode, StringComparison.OrdinalIgnoreCase)).SubjectId,
            SuggestedSemester = row.SuggestedSemester
        }).ToList();
        try
        {
            await repository.SaveAsync(entities, mappings, new AuditLog
            {
                ActorId = actor.UserId, EntityId = actor.UniversityId.Value, EntityType = "Curriculum", Action = "Import",
                Changes = JsonSerializer.Serialize(new { universityId = actor.UniversityId, curriculumIds = entities.Select(c => c.CurriculumId), mappingCount = mappings.Count })
            }, ct);
            if (transaction is not null) await transaction.CommitAsync(ct);
        }
        catch (RepositoryException ex) when (ex.Failure is PersistenceFailure.UniqueConstraint or PersistenceFailure.Concurrency or PersistenceFailure.ForeignKey)
        {
            throw new StaffManagementException(StaffManagementError.Conflict, "IMPORT_CONFLICT", "Academic data changed during import. Validate the workbook and retry.");
        }
        return result with { CreatedCurriculumIds = entities.Select(c => c.CurriculumId).ToList() };
        void Error(string sheet, int row, string column, string code, string message) => errors.Add(new(sheet, row, column, code, message));
    }
}
