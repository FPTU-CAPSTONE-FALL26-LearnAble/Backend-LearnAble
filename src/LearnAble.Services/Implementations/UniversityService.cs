using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Repositories.Queries;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Implementations;
public class UniversityService : IUniversityService
{
    private readonly IUniversityRepository _repository;
    public UniversityService(IUniversityRepository repository) => _repository = repository;
    public async Task<PagedResult<UniversityDto>> GetAllAsync(UniversityQueryParameters parameters)
    {
        var filter = new UniversityFilter
        {
            SearchTerm = parameters.SearchTerm,
            Status = LearnAble.BE.Services.Mappings.EnumMapping.ToPersistence(parameters.Status),
            SortBy = parameters.SortBy,
            PageNumber = parameters.PageNumber,
            PageSize = parameters.PageSize
        };
        var page = await _repository.GetPageAsync(filter);
        return new PagedResult<UniversityDto>
        {
            Items = page.Items.Select(Map).ToList(),
            PageNumber = parameters.PageNumber,
            PageSize = parameters.PageSize,
            TotalCount = page.TotalCount
        };
    }

    public async Task<UniversityDto?> GetByIdAsync(Guid id)
    {
        var entity = await _repository.GetByIdAsync(id);
        return entity is null ? null : Map(entity);
    }

    public async Task<UniversityDto> CreateAsync(CreateUniversityRequest request)
    {
        var duplicate = await _repository.FindAsync(u => u.Code.ToLower() == request.Code.ToLower() || u.Subdomain.ToLower() == request.Subdomain.ToLower() || u.EmailDomain.ToLower() == request.EmailDomain.ToLower());
        if (duplicate.Any())
        {
            throw new DuplicateCodeException("University", request.Code);
        }

        var entity = new University
        {
            Code = request.Code,
            Name = request.Name,
            ShortName = request.ShortName,
            NameEn = request.NameEn,
            Address = request.Address,
            Phone = request.Phone,
            ContactEmail = request.ContactEmail,
            Website = request.Website,
            Subdomain = request.Subdomain,
            EmailDomain = request.EmailDomain,
            Timezone = request.Timezone,
            LogoUrl = request.LogoUrl,
            PrimaryColor = request.PrimaryColor,
            Status = UniversityStatus.Active
        };
        await _repository.AddAsync(entity);
        try
        {
            await _repository.SaveChangesAsync();
        }
        catch (RepositoryException exception)when (exception.Failure == PersistenceFailure.UniqueConstraint)
        {
            throw new DuplicateCodeException("University", request.Code);
        }

        return Map(entity);
    }

    public async Task<bool> UpdateAsync(Guid id, UpdateUniversityRequest request)
    {
        var entity = await _repository.GetByIdAsync(id);
        if (entity is null)
        {
            return false;
        }

        entity.Name = request.Name;
        entity.ShortName = request.ShortName;
        entity.NameEn = request.NameEn;
        entity.Address = request.Address;
        entity.Phone = request.Phone;
        entity.ContactEmail = request.ContactEmail;
        entity.Website = request.Website;
        entity.Timezone = request.Timezone;
        entity.LogoUrl = request.LogoUrl;
        entity.PrimaryColor = request.PrimaryColor;
        entity.UpdatedAt = DateTimeOffset.UtcNow;
        _repository.Update(entity);
        await _repository.SaveChangesAsync();
        return true;
    }

    public Task<bool> DeactivateAsync(Guid id)
    {
        return SetStatusAsync(id, UniversityStatus.Inactive);
    }

    public Task<bool> ActivateAsync(Guid id)
    {
        return SetStatusAsync(id, UniversityStatus.Active);
    }

    private async Task<bool> SetStatusAsync(Guid id, UniversityStatus status)
    {
        var entity = await _repository.GetByIdAsync(id);
        if (entity is null)
        {
            return false;
        }

        entity.Status = status;
        entity.UpdatedAt = DateTimeOffset.UtcNow;
        _repository.Update(entity);
        await _repository.SaveChangesAsync();
        return true;
    }

    private static UniversityDto Map(University u)
    {
        return new(
            u.UniversityId,
            u.Code,
            u.Name,
            u.ShortName,
            u.NameEn,
            u.Address,
            u.Phone,
            u.ContactEmail,
            u.Website,
            u.Subdomain,
            u.EmailDomain,
            u.Timezone,
            u.LogoUrl,
            u.PrimaryColor,
            LearnAble.BE.Services.Mappings.EnumMapping.ToContract(u.Status),
            u.CreatedAt,
            u.UpdatedAt
        );
    }

    public async Task<PagedResult<UniversityLookupDto>> GetPublicLookupAsync(int pageNumber, int pageSize)
    {
        if (pageNumber < 1 || pageNumber > 100000 || pageSize < 1 || pageSize > 100)
        {
            throw new InvalidRequestException("Invalid pagination.");
        }

        var result = await _repository.GetPublicLookupAsync(pageNumber, pageSize);
        return new PagedResult<UniversityLookupDto>
        {
            Items = result.Items.Select(university => new UniversityLookupDto(university.UniversityId, university.Code, university.Name, university.ShortName, university.Subdomain, university.LogoUrl, university.PrimaryColor)).ToList(),
            PageNumber = pageNumber,
            PageSize = pageSize,
            TotalCount = result.TotalCount
        };
    }
}
