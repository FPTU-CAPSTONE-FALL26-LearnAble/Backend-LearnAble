using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Services.Implementations;

public class MajorService : IMajorService
{
    private const string EntityName = "Major";

    private readonly IGenericRepository<Major> _majorRepository;
    private readonly IGenericRepository<Department> _departmentRepository;

    public MajorService(
        IGenericRepository<Major> majorRepository,
        IGenericRepository<Department> departmentRepository)
    {
        _majorRepository = majorRepository;
        _departmentRepository = departmentRepository;
    }

    public async Task<PagedResult<MajorDto>> GetAllAsync(MajorQueryParameters queryParameters)
    {
        var query = _majorRepository.GetQueryable();

        // ---- Search: Code or Name ----
        if (!string.IsNullOrWhiteSpace(queryParameters.SearchTerm))
        {
            var term = queryParameters.SearchTerm.Trim().ToLower();
            query = query.Where(m =>
                m.MajorCode.ToLower().Contains(term) ||
                m.MajorName.ToLower().Contains(term));
        }

        // ---- Filter ----
        if (queryParameters.DepartmentId.HasValue)
        {
            query = query.Where(m => m.DepartmentId == queryParameters.DepartmentId.Value);
        }
        if (queryParameters.IsActive.HasValue)
        {
            query = query.Where(m => m.IsActive == queryParameters.IsActive.Value);
        }

        // ---- Sort: prefix "-" for descending ----
        var sortInput = string.IsNullOrWhiteSpace(queryParameters.SortBy) ? "MajorCode" : queryParameters.SortBy.Trim();
        var isDescending = sortInput.StartsWith('-');
        var sortField = (isDescending ? sortInput[1..] : sortInput).ToLower();

        query = sortField switch
        {
            "majorname" => isDescending
                ? query.OrderByDescending(m => m.MajorName)
                : query.OrderBy(m => m.MajorName),
            "createdat" => isDescending
                ? query.OrderByDescending(m => m.CreatedAt)
                : query.OrderBy(m => m.CreatedAt),
            _ => isDescending
                ? query.OrderByDescending(m => m.MajorCode)
                : query.OrderBy(m => m.MajorCode)
        };

        // ---- Paging ----
        var totalCount = await query.CountAsync();

        var items = await query
            .Skip((queryParameters.PageNumber - 1) * queryParameters.PageSize)
            .Take(queryParameters.PageSize)
            .ToListAsync();

        return new PagedResult<MajorDto>
        {
            Items = items.Select(MapToDto).ToList(),
            PageNumber = queryParameters.PageNumber,
            PageSize = queryParameters.PageSize,
            TotalCount = totalCount
        };
    }

    public async Task<MajorDto?> GetByIdAsync(Guid id)
    {
        var major = await _majorRepository.GetByIdAsync(id);
        return major is null ? null : MapToDto(major);
    }

    public async Task<MajorDto> CreateAsync(CreateMajorRequest request)
    {
        var department = await _departmentRepository.GetByIdAsync(request.DepartmentId);
        if (department is null)
            throw new EntityNotFoundException("Department", request.DepartmentId);

        var existing = await _majorRepository.FindAsync(m =>
            m.MajorCode.ToLower() == request.MajorCode.ToLower());
        if (existing.Any())
            throw new DuplicateCodeException(EntityName, request.MajorCode);

        var major = new Major
        {
            DepartmentId = request.DepartmentId,
            MajorCode = request.MajorCode,
            MajorName = request.MajorName,
            Description = request.Description,
            IsActive = true
        };

        await _majorRepository.AddAsync(major);
        try
        {
            await _majorRepository.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            throw new DuplicateCodeException(EntityName, request.MajorCode);
        }

        return MapToDto(major);
    }

    public async Task<bool> UpdateAsync(Guid id, UpdateMajorRequest request)
    {
        var major = await _majorRepository.GetByIdAsync(id);
        if (major is null) return false;

        major.MajorName = request.MajorName;
        major.Description = request.Description;
        major.UpdatedAt = DateTimeOffset.UtcNow;

        _majorRepository.Update(major);
        await _majorRepository.SaveChangesAsync();
        return true;
    }

    public Task<bool> DeactivateAsync(Guid id) => SetActiveAsync(id, false);

    public Task<bool> ActivateAsync(Guid id) => SetActiveAsync(id, true);

    private async Task<bool> SetActiveAsync(Guid id, bool isActive)
    {
        var major = await _majorRepository.GetByIdAsync(id);
        if (major is null) return false;

        major.IsActive = isActive;
        major.UpdatedAt = DateTimeOffset.UtcNow;

        _majorRepository.Update(major);
        await _majorRepository.SaveChangesAsync();
        return true;
    }

    private static MajorDto MapToDto(Major major) => new(
        major.MajorId, major.DepartmentId, major.MajorCode, major.MajorName,
        major.Description, major.IsActive, major.CreatedAt, major.UpdatedAt);
}
