using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Services.Implementations;

public class DepartmentService : IDepartmentService
{
    private const string EntityName = "Department";

    private readonly IGenericRepository<Department> _departmentRepository;
    private readonly IGenericRepository<University> _universityRepository;

    public DepartmentService(IGenericRepository<Department> departmentRepository, IGenericRepository<University> universityRepository)
    {
        _departmentRepository = departmentRepository;
        _universityRepository = universityRepository;
    }

    public async Task<PagedResult<DepartmentDto>> GetAllAsync(DepartmentQueryParameters queryParameters)
    {
        var query = _departmentRepository.GetQueryable();

        // ---- Search: Code or Name ----
        if (!string.IsNullOrWhiteSpace(queryParameters.SearchTerm))
        {
            var term = queryParameters.SearchTerm.Trim().ToLower();
            query = query.Where(d =>
                d.DepartmentCode.ToLower().Contains(term) ||
                d.DepartmentName.ToLower().Contains(term));
        }

        // ---- Filter ----
        if (queryParameters.IsActive.HasValue)
        {
            query = query.Where(d => d.IsActive == queryParameters.IsActive.Value);
        }
        if (queryParameters.UniversityId.HasValue) query = query.Where(d => d.UniversityId == queryParameters.UniversityId.Value);

        // ---- Sort: prefix "-" for descending ----
        var sortInput = string.IsNullOrWhiteSpace(queryParameters.SortBy) ? "DepartmentCode" : queryParameters.SortBy.Trim();
        var isDescending = sortInput.StartsWith('-');
        var sortField = (isDescending ? sortInput[1..] : sortInput).ToLower();

        query = sortField switch
        {
            "departmentname" => isDescending
                ? query.OrderByDescending(d => d.DepartmentName)
                : query.OrderBy(d => d.DepartmentName),
            "createdat" => isDescending
                ? query.OrderByDescending(d => d.CreatedAt)
                : query.OrderBy(d => d.CreatedAt),
            _ => isDescending
                ? query.OrderByDescending(d => d.DepartmentCode)
                : query.OrderBy(d => d.DepartmentCode)
        };

        // ---- Paging ----
        var totalCount = await query.CountAsync();

        var items = await query
            .Skip((queryParameters.PageNumber - 1) * queryParameters.PageSize)
            .Take(queryParameters.PageSize)
            .ToListAsync();

        return new PagedResult<DepartmentDto>
        {
            Items = items.Select(MapToDto).ToList(),
            PageNumber = queryParameters.PageNumber,
            PageSize = queryParameters.PageSize,
            TotalCount = totalCount
        };
    }

    public async Task<DepartmentDto?> GetByIdAsync(Guid id)
    {
        var department = await _departmentRepository.GetByIdAsync(id);
        return department is null ? null : MapToDto(department);
    }

    public async Task<DepartmentDto> CreateAsync(CreateDepartmentRequest request)
    {
        if (request.UniversityId != Guid.Empty && await _universityRepository.GetByIdAsync(request.UniversityId) is null) throw new EntityNotFoundException("University", request.UniversityId);
        var existing = await _departmentRepository.FindAsync(d =>
            d.DepartmentCode.ToLower() == request.DepartmentCode.ToLower());
        if (existing.Any())
            throw new DuplicateCodeException(EntityName, request.DepartmentCode);

        var department = new Department
        {
            UniversityId = request.UniversityId,
            DepartmentCode = request.DepartmentCode,
            DepartmentName = request.DepartmentName,
            Description = request.Description,
            IsActive = true
        };

        await _departmentRepository.AddAsync(department);
        try
        {
            await _departmentRepository.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            throw new DuplicateCodeException(EntityName, request.DepartmentCode);
        }

        return MapToDto(department);
    }

    public async Task<bool> UpdateAsync(Guid id, UpdateDepartmentRequest request)
    {
        var department = await _departmentRepository.GetByIdAsync(id);
        if (department is null) return false;

        department.DepartmentName = request.DepartmentName;
        department.Description = request.Description;
        department.UpdatedAt = DateTimeOffset.UtcNow;

        _departmentRepository.Update(department);
        await _departmentRepository.SaveChangesAsync();
        return true;
    }

    public Task<bool> DeactivateAsync(Guid id) => SetActiveAsync(id, false);

    public Task<bool> ActivateAsync(Guid id) => SetActiveAsync(id, true);

    private async Task<bool> SetActiveAsync(Guid id, bool isActive)
    {
        var department = await _departmentRepository.GetByIdAsync(id);
        if (department is null) return false;

        department.IsActive = isActive;
        department.UpdatedAt = DateTimeOffset.UtcNow;

        _departmentRepository.Update(department);
        await _departmentRepository.SaveChangesAsync();
        return true;
    }

    private static DepartmentDto MapToDto(Department department) => new(
        department.DepartmentId, department.UniversityId, department.DepartmentCode, department.DepartmentName,
        department.Description, department.IsActive, department.CreatedAt, department.UpdatedAt);
}
