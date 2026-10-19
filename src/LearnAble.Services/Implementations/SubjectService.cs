using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Services.Implementations;

public class SubjectService : ISubjectService
{
    private const string EntityName = "Subject";

    private readonly IGenericRepository<Subject> _subjectRepository;
    private readonly IGenericRepository<Department> _departmentRepository;
    private readonly IGenericRepository<University> _universityRepository;

    public SubjectService(
        IGenericRepository<Subject> subjectRepository,
        IGenericRepository<Department> departmentRepository,
        IGenericRepository<University> universityRepository)
    {
        _subjectRepository = subjectRepository;
        _departmentRepository = departmentRepository;
        _universityRepository = universityRepository;
    }

    public async Task<PagedResult<SubjectDto>> GetAllAsync(SubjectQueryParameters queryParameters)
    {
        var query = _subjectRepository.GetQueryable();

        // ---- Search: Code or English name ----
        if (!string.IsNullOrWhiteSpace(queryParameters.SearchTerm))
        {
            var term = queryParameters.SearchTerm.Trim().ToLower();
            query = query.Where(s =>
                s.SubjectCode.ToLower().Contains(term) ||
                s.SubjectNameEn.ToLower().Contains(term));
        }

        // ---- Filter ----
        if (queryParameters.DepartmentId.HasValue)
        {
            query = query.Where(s => s.DepartmentId == queryParameters.DepartmentId.Value);
        }
        if (queryParameters.UniversityId.HasValue) query = query.Where(s => s.UniversityId == queryParameters.UniversityId.Value);
        if (queryParameters.IsActive.HasValue)
        {
            query = query.Where(s => s.IsActive == queryParameters.IsActive.Value);
        }

        // ---- Sort: prefix "-" for descending ----
        var sortInput = string.IsNullOrWhiteSpace(queryParameters.SortBy) ? "SubjectCode" : queryParameters.SortBy.Trim();
        var isDescending = sortInput.StartsWith('-');
        var sortField = (isDescending ? sortInput[1..] : sortInput).ToLower();

        query = sortField switch
        {
            "subjectnameen" => isDescending
                ? query.OrderByDescending(s => s.SubjectNameEn)
                : query.OrderBy(s => s.SubjectNameEn),
            "createdat" => isDescending
                ? query.OrderByDescending(s => s.CreatedAt)
                : query.OrderBy(s => s.CreatedAt),
            _ => isDescending
                ? query.OrderByDescending(s => s.SubjectCode)
                : query.OrderBy(s => s.SubjectCode)
        };

        // ---- Paging ----
        var totalCount = await query.CountAsync();

        var items = await query
            .Skip((queryParameters.PageNumber - 1) * queryParameters.PageSize)
            .Take(queryParameters.PageSize)
            .ToListAsync();

        return new PagedResult<SubjectDto>
        {
            Items = items.Select(MapToDto).ToList(),
            PageNumber = queryParameters.PageNumber,
            PageSize = queryParameters.PageSize,
            TotalCount = totalCount
        };
    }

    public async Task<SubjectDto?> GetByIdAsync(Guid id)
    {
        var subject = await _subjectRepository.GetByIdAsync(id);
        return subject is null ? null : MapToDto(subject);
    }

    public async Task<SubjectDto> CreateAsync(CreateSubjectRequest request)
    {
        if (request.UniversityId != Guid.Empty && await _universityRepository.GetByIdAsync(request.UniversityId) is null) throw new EntityNotFoundException("University", request.UniversityId);
        // department_id is nullable: a subject may belong to no department.
        if (request.DepartmentId.HasValue)
        {
            var department = await _departmentRepository.GetByIdAsync(request.DepartmentId.Value);
            if (department is null)
                throw new EntityNotFoundException("Department", request.DepartmentId.Value);
            if (request.UniversityId != Guid.Empty && department.UniversityId != request.UniversityId) throw new InvalidRequestException("Department must belong to the same university as the subject.");
        }

        var existing = await _subjectRepository.FindAsync(s =>
            s.SubjectCode.ToLower() == request.SubjectCode.ToLower());
        if (existing.Any())
            throw new DuplicateCodeException(EntityName, request.SubjectCode);

        var subject = new Subject
        {
            UniversityId = request.UniversityId,
            DepartmentId = request.DepartmentId,
            SubjectCode = request.SubjectCode,
            SubjectNameEn = request.SubjectNameEn,
            SubjectNameVi = request.SubjectNameVi,
            Description = request.Description,
            IsActive = true
        };

        await _subjectRepository.AddAsync(subject);
        try
        {
            await _subjectRepository.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            throw new DuplicateCodeException(EntityName, request.SubjectCode);
        }

        return MapToDto(subject);
    }

    public async Task<bool> UpdateAsync(Guid id, UpdateSubjectRequest request)
    {
        var subject = await _subjectRepository.GetByIdAsync(id);
        if (subject is null) return false;

        subject.SubjectNameEn = request.SubjectNameEn;
        subject.SubjectNameVi = request.SubjectNameVi;
        subject.Description = request.Description;
        subject.UpdatedAt = DateTimeOffset.UtcNow;

        _subjectRepository.Update(subject);
        await _subjectRepository.SaveChangesAsync();
        return true;
    }

    public Task<bool> DeactivateAsync(Guid id) => SetActiveAsync(id, false);

    public Task<bool> ActivateAsync(Guid id) => SetActiveAsync(id, true);

    private async Task<bool> SetActiveAsync(Guid id, bool isActive)
    {
        var subject = await _subjectRepository.GetByIdAsync(id);
        if (subject is null) return false;

        subject.IsActive = isActive;
        subject.UpdatedAt = DateTimeOffset.UtcNow;

        _subjectRepository.Update(subject);
        await _subjectRepository.SaveChangesAsync();
        return true;
    }

    private static SubjectDto MapToDto(Subject subject) => new(
        subject.SubjectId, subject.UniversityId, subject.DepartmentId, subject.SubjectCode, subject.SubjectNameEn,
        subject.SubjectNameVi, subject.Description, subject.IsActive,
        subject.CreatedAt, subject.UpdatedAt);
}
