using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Repositories.Queries;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Implementations;

public class MajorService : IMajorService
{
    private const string EntityName = "Major";
    private readonly IMajorRepository _majorRepository;
    private readonly IGenericRepository<Department> _departmentRepository;

    public MajorService(IMajorRepository majorRepository, IGenericRepository<Department> departmentRepository)
    {
        _majorRepository = majorRepository;
        _departmentRepository = departmentRepository;
    }

    public async Task<PagedResult<MajorDto>> GetAllAsync(MajorQueryParameters queryParameters)
    {
        var filter = new MajorFilter
        {
            SearchTerm = queryParameters.SearchTerm,
            DepartmentId = queryParameters.DepartmentId,
            IsActive = queryParameters.IsActive,
            SortBy = queryParameters.SortBy,
            PageNumber = queryParameters.PageNumber,
            PageSize = queryParameters.PageSize
        };
        var page = await _majorRepository.GetPageAsync(filter);
        return new PagedResult<MajorDto>
        {
            Items = page.Items.Select(MapToDto).ToList(),
            PageNumber = queryParameters.PageNumber,
            PageSize = queryParameters.PageSize,
            TotalCount = page.TotalCount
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
        {
            throw new EntityNotFoundException("Department", request.DepartmentId);
        }

        var existing = await _majorRepository.FindAsync(m => m.MajorCode.ToLower() == request.MajorCode.ToLower());
        if (existing.Any())
        {
            throw new DuplicateCodeException(EntityName, request.MajorCode);
        }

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
        catch (RepositoryException exception) when (exception.Failure == PersistenceFailure.UniqueConstraint)
        {
            throw new DuplicateCodeException(EntityName, request.MajorCode);
        }

        return MapToDto(major);
    }

    public async Task<bool> UpdateAsync(Guid id, UpdateMajorRequest request)
    {
        var major = await _majorRepository.GetByIdAsync(id);
        if (major is null)
        {
            return false;
        }

        major.MajorName = request.MajorName;
        major.Description = request.Description;
        major.UpdatedAt = DateTimeOffset.UtcNow;
        _majorRepository.Update(major);
        await _majorRepository.SaveChangesAsync();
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
        var major = await _majorRepository.GetByIdAsync(id);
        if (major is null)
        {
            return false;
        }

        major.IsActive = isActive;
        major.UpdatedAt = DateTimeOffset.UtcNow;
        _majorRepository.Update(major);
        await _majorRepository.SaveChangesAsync();
        return true;
    }

    private static MajorDto MapToDto(Major major)
    {
        return new(major.MajorId, major.DepartmentId, major.MajorCode, major.MajorName, major.Description, major.IsActive, major.CreatedAt, major.UpdatedAt);
    }
}
