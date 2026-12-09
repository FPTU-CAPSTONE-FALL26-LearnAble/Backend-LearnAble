using System.Text.Json;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Mappings;
namespace LearnAble.BE.Services.Implementations;

public sealed class StaffAcademicService(IStaffAcademicRepository repository, IUniversityAccessContext access) : IStaffAcademicService
{
    public async Task<UniversityExamPolicyDto> GetPolicyAsync(Guid universityId, CancellationToken ct)
    {
        await RequireActorAsync(false, ct);
        await RequireUniversityAsync(universityId, ct);
        return Map(await repository.GetPolicyAsync(universityId, ct) ?? new UniversityExamPolicy { UniversityId = universityId }, false);
    }
    public async Task<UniversityExamPolicyDto> SetPolicyAsync(Guid universityId, UniversityExamPolicyRequest request, Guid revision, CancellationToken ct)
    {
        var actor = await RequireActorAsync(true, ct);
        if (request.DefaultDurationMinutes is < 1 or > 1440 || !Enum.IsDefined(request.ScoringPolicy) || !Enum.IsDefined(request.CameraUnavailablePolicy))
            throw new InvalidRequestException("Invalid exam defaults: duration must be 1–1440 minutes and policies must be supported values.");
        await using var transaction = await repository.BeginWriteAsync(AcademicResource.University, universityId, ct);
        await RequireUniversityAsync(universityId, ct);
        var policy = await repository.GetPolicyAsync(universityId, ct);
        var isNew = policy is null;
        policy ??= new UniversityExamPolicy { UniversityId = universityId };
        CheckRevision(policy.Revision, revision);
        var before = Map(policy, false);
        policy.DefaultDurationMinutes = request.DefaultDurationMinutes;
        policy.ShuffleQuestions = request.ShuffleQuestions;
        policy.ShuffleOptions = request.ShuffleOptions;
        policy.ScoringPolicy = EnumMapping.ToPersistence(request.ScoringPolicy);
        policy.CameraRequired = request.CameraRequired;
        policy.CameraUnavailablePolicy = EnumMapping.ToPersistence(request.CameraUnavailablePolicy);
        policy.Revision = Guid.NewGuid();
        policy.UpdatedBy = actor.UserId;
        policy.UpdatedAt = DateTimeOffset.UtcNow;
        await repository.SavePolicyAsync(policy, isNew, Audit(actor, universityId, "UniversityExamPolicy", "UpdateDefaults", before, Map(policy, true)), ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
        return Map(policy, true);
    }
    public async Task<CurriculumSubjectsDto> GetSubjectsAsync(Guid curriculumId, CancellationToken ct)
    {
        var curriculum = await repository.GetCurriculumAsync(curriculumId, ct) ?? throw Missing("Curriculum");
        return await SubjectsDtoAsync(curriculum, ct);
    }
    public async Task<CurriculumSubjectsDto> SetSubjectsAsync(Guid curriculumId, SetCurriculumSubjectsRequest request, Guid revision, CancellationToken ct)
    {
        var actor = await RequireActorAsync(true, ct);
        if (request.SubjectIds is null || request.SubjectIds.Count > 1000 || request.SubjectIds.Contains(Guid.Empty) || request.SubjectIds.Distinct().Count() != request.SubjectIds.Count)
            throw new InvalidRequestException("SubjectIds must contain at most 1000 distinct non-empty IDs.");
        await using var transaction = await repository.BeginWriteAsync(AcademicResource.Curriculum, curriculumId, ct);
        var curriculum = await repository.GetCurriculumAsync(curriculumId, ct) ?? throw Missing("Curriculum");
        CheckRevision(curriculum.SubjectsRevision, revision);
        if (curriculum.Status != CurriculumStatus.Draft)
            throw new StaffManagementException(StaffManagementError.Conflict, "CURRICULUM_NOT_DRAFT", "Only a Draft curriculum can change its subjects.");
        var subjects = await repository.GetSubjectsAsync(request.SubjectIds, ct);
        if (subjects.Count != request.SubjectIds.Count || subjects.Any(s => !s.IsActive || s.UniversityId != actor.UniversityId))
            throw new InvalidRequestException("All subjects must be active and belong to the current university.");
        var before = await SubjectsDtoAsync(curriculum, ct);
        curriculum.SubjectsRevision = Guid.NewGuid();
        curriculum.UpdatedAt = DateTimeOffset.UtcNow;
        await repository.ReplaceSubjectsAsync(curriculum, request.SubjectIds, Audit(actor, curriculumId, "CurriculumSubjects", "ReplaceSubjects", before, request), ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
        return await SubjectsDtoAsync(curriculum, ct);
    }
    public async Task<StudentAcademicDto> UpdateStudentAsync(Guid userId, UpdateStudentAcademicRequest request, Guid revision, CancellationToken ct)
    {
        var actor = await RequireActorAsync(true, ct);
        if (request.MajorId == Guid.Empty || request.CurriculumId == Guid.Empty || request.IntakeYear is < 1900 or > 2100)
            throw new InvalidRequestException("Major and curriculum are required; intake year must be from 1900 to 2100 when provided.");
        await using var transaction = await repository.BeginWriteAsync(AcademicResource.Student, userId, ct);
        var profile = await repository.GetStudentAsync(userId, ct) ?? throw Missing("Student profile");
        CheckRevision(profile.AcademicRevision, revision);
        if (await repository.HasActiveAttemptAsync(userId, ct))
            throw new StaffManagementException(StaffManagementError.Conflict, "STUDENT_EXAM_ACTIVE", "Academic information cannot change while the student is taking an exam.");
        var major = await repository.GetMajorAsync(request.MajorId, ct) ?? throw Missing("Major");
        var curriculum = await repository.GetCurriculumAsync(request.CurriculumId, ct) ?? throw Missing("Curriculum");
        if (curriculum.MajorId != major.MajorId || major.Department.UniversityId != actor.UniversityId || profile.AppUser.UniversityId != actor.UniversityId)
            throw new InvalidRequestException("The curriculum must belong to the selected major in the student's university.");
        var before = Map(profile);
        profile.MajorId = request.MajorId;
        profile.CurriculumId = request.CurriculumId;
        profile.IntakeYear = request.IntakeYear ?? curriculum.IntakeYear;
        profile.AcademicRevision = Guid.NewGuid();
        profile.UpdatedAt = DateTimeOffset.UtcNow;
        var result = Map(profile);
        await repository.SaveStudentAsync(profile, Audit(actor, userId, "StudentAcademicProfile", "UpdateAcademicProfile", before, result), ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
        return result;
    }
    private async Task<AppUser> RequireActorAsync(bool write, CancellationToken ct)
    {
        var actor = access.UserId.HasValue ? await repository.GetActorAsync(access.UserId.Value, ct) : null;
        if (actor is null || actor.Status != UserStatus.Active || actor.UniversityId != access.UniversityId || actor.Role != UserRole.Staff && (write || actor.Role != UserRole.Examiner))
            throw new AccessDeniedException(write ? "Only Staff can update university academic settings." : "Only Staff and Examiner can read exam defaults.");
        return actor;
    }
    private async Task RequireUniversityAsync(Guid id, CancellationToken ct)
    {
        if (id != access.UniversityId || await repository.GetUniversityAsync(id, ct) is null) throw Missing("University");
    }
    private async Task<CurriculumSubjectsDto> SubjectsDtoAsync(Curriculum curriculum, CancellationToken ct) =>
        new(curriculum.CurriculumId, curriculum.SubjectsRevision, (await repository.GetCurriculumMappingsAsync(curriculum.CurriculumId, ct))
            .Select(m => new CurriculumSubjectDto(m.SubjectId, m.Subject.SubjectCode, m.Subject.SubjectNameEn, m.Subject.SubjectNameVi, m.Subject.IsActive, m.SuggestedSemester)).ToList());
    private static UniversityExamPolicyDto Map(UniversityExamPolicy p, bool configured) => new(p.UniversityId, p.DefaultDurationMinutes, p.ShuffleQuestions, p.ShuffleOptions,
        EnumMapping.ToContract(p.ScoringPolicy), p.CameraRequired, EnumMapping.ToContract(p.CameraUnavailablePolicy), configured || p.Revision != Guid.Empty, p.Revision,
        p.UpdatedBy == Guid.Empty ? null : p.UpdatedBy, p.UpdatedAt == default ? null : p.UpdatedAt);
    private static StudentAcademicDto Map(StudentProfile p) => new(p.UserId, p.MajorId, p.CurriculumId, p.IntakeYear, p.AcademicRevision);
    private static void CheckRevision(Guid current, Guid expected)
    {
        if (current != expected) throw new StaffManagementException(StaffManagementError.PreconditionFailed, "RESOURCE_CHANGED", "Resource changed. Reload and retry.");
    }
    private static StaffManagementException Missing(string resource) => new(StaffManagementError.NotFound, "RESOURCE_NOT_FOUND", resource + " not found.");
    private static AuditLog Audit(AppUser actor, Guid id, string type, string action, object before, object after) => new()
    {
        ActorId = actor.UserId, EntityId = id, EntityType = type, Action = action,
        Changes = JsonSerializer.Serialize(new { universityId = actor.UniversityId, before, after })
    };
}
