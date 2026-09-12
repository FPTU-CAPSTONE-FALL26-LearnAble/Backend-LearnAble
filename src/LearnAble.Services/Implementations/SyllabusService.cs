using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Services.Implementations;

public class SyllabusService : ISyllabusService
{
    private const string EntityName = "Syllabus";

    private readonly IGenericRepository<Syllabus> _syllabusRepository;
    private readonly IGenericRepository<Subject> _subjectRepository;

    public SyllabusService(
        IGenericRepository<Syllabus> syllabusRepository,
        IGenericRepository<Subject> subjectRepository)
    {
        _syllabusRepository = syllabusRepository;
        _subjectRepository = subjectRepository;
    }

    public async Task<PagedResult<SyllabusDto>> GetAllAsync(SyllabusQueryParameters queryParameters)
    {
        var query = _syllabusRepository.GetQueryable();

        // ---- Search: Code or Name ----
        if (!string.IsNullOrWhiteSpace(queryParameters.SearchTerm))
        {
            var term = queryParameters.SearchTerm.Trim().ToLower();
            query = query.Where(s =>
                s.SyllabusCode.ToLower().Contains(term) ||
                s.SyllabusName.ToLower().Contains(term));
        }

        // ---- Filter ----
        if (queryParameters.SubjectId.HasValue)
        {
            query = query.Where(s => s.SubjectId == queryParameters.SubjectId.Value);
        }
        if (queryParameters.CreatedBy.HasValue)
        {
            query = query.Where(s => s.CreatedBy == queryParameters.CreatedBy.Value);
        }
        if (queryParameters.IsActive.HasValue)
        {
            query = query.Where(s => s.IsActive == queryParameters.IsActive.Value);
        }

        // ---- Sort: prefix "-" for descending ----
        var sortInput = string.IsNullOrWhiteSpace(queryParameters.SortBy) ? "SyllabusCode" : queryParameters.SortBy.Trim();
        var isDescending = sortInput.StartsWith('-');
        var sortField = (isDescending ? sortInput[1..] : sortInput).ToLower();

        query = sortField switch
        {
            "syllabusname" => isDescending
                ? query.OrderByDescending(s => s.SyllabusName)
                : query.OrderBy(s => s.SyllabusName),
            "createdat" => isDescending
                ? query.OrderByDescending(s => s.CreatedAt)
                : query.OrderBy(s => s.CreatedAt),
            _ => isDescending
                ? query.OrderByDescending(s => s.SyllabusCode)
                : query.OrderBy(s => s.SyllabusCode)
        };

        // ---- Paging ----
        var totalCount = await query.CountAsync();

        var items = await query
            .Skip((queryParameters.PageNumber - 1) * queryParameters.PageSize)
            .Take(queryParameters.PageSize)
            .ToListAsync();

        return new PagedResult<SyllabusDto>
        {
            Items = items.Select(MapToDto).ToList(),
            PageNumber = queryParameters.PageNumber,
            PageSize = queryParameters.PageSize,
            TotalCount = totalCount
        };
    }

    public async Task<SyllabusDto?> GetByIdAsync(Guid id)
    {
        var syllabus = await _syllabusRepository.GetByIdAsync(id);
        return syllabus is null ? null : MapToDto(syllabus);
    }

    public async Task<SyllabusDto> CreateAsync(CreateSyllabusRequest request)
    {
        var subject = await _subjectRepository.GetByIdAsync(request.SubjectId);
        if (subject is null)
            throw new EntityNotFoundException("Subject", request.SubjectId);

        var existing = await _syllabusRepository.FindAsync(s =>
            s.SyllabusCode.ToLower() == request.SyllabusCode.ToLower());
        if (existing.Any())
            throw new DuplicateCodeException(EntityName, request.SyllabusCode);

        var syllabus = new Syllabus
        {
            SubjectId = request.SubjectId,
            CreatedBy = request.CreatedBy,
            AuthorRole = request.AuthorRole,
            SyllabusCode = request.SyllabusCode,
            SyllabusName = request.SyllabusName,
            Version = request.Version,
            IsActive = true
        };

        await _syllabusRepository.AddAsync(syllabus);
        try
        {
            await _syllabusRepository.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Either the unique code raced us, or the composite FK
            // (created_by, author_role) -> app_user(user_id, role) no longer resolves.
            throw new DuplicateCodeException(EntityName, request.SyllabusCode);
        }

        return MapToDto(syllabus);
    }

    public async Task<bool> UpdateAsync(Guid id, UpdateSyllabusRequest request)
    {
        var syllabus = await _syllabusRepository.GetByIdAsync(id);
        if (syllabus is null) return false;

        syllabus.SyllabusName = request.SyllabusName;
        syllabus.Version = request.Version;
        syllabus.UpdatedAt = DateTimeOffset.UtcNow;

        _syllabusRepository.Update(syllabus);
        await _syllabusRepository.SaveChangesAsync();
        return true;
    }

    public Task<bool> DeactivateAsync(Guid id) => SetActiveAsync(id, false);

    public Task<bool> ActivateAsync(Guid id) => SetActiveAsync(id, true);

    private async Task<bool> SetActiveAsync(Guid id, bool isActive)
    {
        var syllabus = await _syllabusRepository.GetByIdAsync(id);
        if (syllabus is null) return false;

        syllabus.IsActive = isActive;
        syllabus.UpdatedAt = DateTimeOffset.UtcNow;

        _syllabusRepository.Update(syllabus);
        await _syllabusRepository.SaveChangesAsync();
        return true;
    }

    private static SyllabusDto MapToDto(Syllabus syllabus) => new(
        syllabus.SyllabusId, syllabus.SubjectId, syllabus.CreatedBy, syllabus.AuthorRole,
        syllabus.SyllabusCode, syllabus.SyllabusName, syllabus.Version, syllabus.IsActive,
        syllabus.CreatedAt, syllabus.UpdatedAt);
}
