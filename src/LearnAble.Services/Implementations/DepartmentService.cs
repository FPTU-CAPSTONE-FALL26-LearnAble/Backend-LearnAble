using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Repositories.Queries;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Implementations;

public class DepartmentService : IDepartmentService
{
    private const string EntityName = "Department";
    private readonly IDepartmentRepository _departmentRepository;
    private readonly IGenericRepository<University> _universityRepository;

    public DepartmentService(IDepartmentRepository departmentRepository, IGenericRepository<University> universityRepository)
    {
        _departmentRepository = departmentRepository;
        _universityRepository = universityRepository;
    }

    public async Task<PagedResult<DepartmentDto>> GetAllAsync(DepartmentQueryParameters queryParameters)
    {
        var filter = new DepartmentFilter
        {
            SearchTerm = queryParameters.SearchTerm,
            IsActive = queryParameters.IsActive,
            UniversityId = queryParameters.UniversityId,
            SortBy = queryParameters.SortBy,
            PageNumber = queryParameters.PageNumber,
            PageSize = queryParameters.PageSize
        };
        var page = await _departmentRepository.GetPageAsync(filter);
        return new PagedResult<DepartmentDto>
        {
            Items = page.Items.Select(MapToDto).ToList(),
            PageNumber = queryParameters.PageNumber,
            PageSize = queryParameters.PageSize,
            TotalCount = page.TotalCount
        };
    }

    public async Task<DepartmentDto?> GetByIdAsync(Guid id)
    {
        var department = await _departmentRepository.GetByIdAsync(id);
        return department is null ? null : MapToDto(department);
    }

    public async Task<DepartmentDto> CreateAsync(CreateDepartmentRequest request)
    {
        if (request.UniversityId != Guid.Empty && await _universityRepository.GetByIdAsync(request.UniversityId) is null)
        {
            throw new EntityNotFoundException("University", request.UniversityId);
        }

        var existing = await _departmentRepository.FindAsync(d => d.DepartmentCode.ToLower() == request.DepartmentCode.ToLower());
        if (existing.Any())
        {
            throw new DuplicateCodeException(EntityName, request.DepartmentCode);
        }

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
        catch (RepositoryException exception) when (exception.Failure == PersistenceFailure.UniqueConstraint)
        {
            throw new DuplicateCodeException(EntityName, request.DepartmentCode);
        }

        return MapToDto(department);
    }

    public async Task<bool> UpdateAsync(Guid id, UpdateDepartmentRequest request)
    {
        var department = await _departmentRepository.GetByIdAsync(id);
        if (department is null)
        {
            return false;
        }

        department.DepartmentName = request.DepartmentName;
        department.Description = request.Description;
        department.UpdatedAt = DateTimeOffset.UtcNow;
        _departmentRepository.Update(department);
        await _departmentRepository.SaveChangesAsync();
        return true;
    }

    public Task<bool> DeactivateAsync(Guid id)
    {
        return SetActiveAsync(id, false);
    }

    public Task<bool> ActivateAsync(Guid id)
    {
        return SetActiveAsync(id, true);
    }

    private async Task<bool> SetActiveAsync(Guid id, bool isActive)
    {
        var department = await _departmentRepository.GetByIdAsync(id);
        if (department is null)
        {
            return false;
        }

        department.IsActive = isActive;
        department.UpdatedAt = DateTimeOffset.UtcNow;
        _departmentRepository.Update(department);
        await _departmentRepository.SaveChangesAsync();
        return true;
    }

    private static DepartmentDto MapToDto(Department department)
    {
        return new(
            department.DepartmentId,
            department.UniversityId,
            department.DepartmentCode,
            department.DepartmentName,
            department.Description,
            department.IsActive,
            department.CreatedAt,
            department.UpdatedAt
        );
    }
}
