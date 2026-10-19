using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Services.Implementations;

public class UniversityService : IUniversityService
{
    private readonly IGenericRepository<University> _repository;
    public UniversityService(IGenericRepository<University> repository) => _repository = repository;
    public async Task<PagedResult<UniversityDto>> GetAllAsync(UniversityQueryParameters parameters)
    {
        var query = _repository.GetQueryable();
        if (!string.IsNullOrWhiteSpace(parameters.SearchTerm)) { var term = parameters.SearchTerm.Trim().ToLower(); query = query.Where(u => u.Code.ToLower().Contains(term) || u.Name.ToLower().Contains(term) || u.NameEn.ToLower().Contains(term)); }
        if (parameters.Status.HasValue) query = query.Where(u => u.Status == parameters.Status.Value);
        var descending = parameters.SortBy.StartsWith('-'); var field = (descending ? parameters.SortBy[1..] : parameters.SortBy).ToLower();
        query = field switch { "name" => descending ? query.OrderByDescending(u => u.Name) : query.OrderBy(u => u.Name), "createdat" => descending ? query.OrderByDescending(u => u.CreatedAt) : query.OrderBy(u => u.CreatedAt), _ => descending ? query.OrderByDescending(u => u.Code) : query.OrderBy(u => u.Code) };
        var total = await query.CountAsync();
        var items = await query.Skip((parameters.PageNumber - 1) * parameters.PageSize).Take(parameters.PageSize).ToListAsync();
        return new PagedResult<UniversityDto> { Items = items.Select(Map).ToList(), PageNumber = parameters.PageNumber, PageSize = parameters.PageSize, TotalCount = total };
    }
    public async Task<UniversityDto?> GetByIdAsync(Guid id) { var entity = await _repository.GetByIdAsync(id); return entity is null ? null : Map(entity); }
    public async Task<UniversityDto> CreateAsync(CreateUniversityRequest request)
    {
        var duplicate = await _repository.FindAsync(u => u.Code.ToLower() == request.Code.ToLower() || u.Subdomain.ToLower() == request.Subdomain.ToLower() || u.EmailDomain.ToLower() == request.EmailDomain.ToLower());
        if (duplicate.Any()) throw new DuplicateCodeException("University", request.Code);
        var entity = new University { Code = request.Code, Name = request.Name, ShortName = request.ShortName, NameEn = request.NameEn, Address = request.Address, Phone = request.Phone, ContactEmail = request.ContactEmail, Website = request.Website, Subdomain = request.Subdomain, EmailDomain = request.EmailDomain, Timezone = request.Timezone, LogoUrl = request.LogoUrl, PrimaryColor = request.PrimaryColor, Status = UniversityStatus.Active };
        await _repository.AddAsync(entity);
        try { await _repository.SaveChangesAsync(); } catch (DbUpdateException) { throw new DuplicateCodeException("University", request.Code); }
        return Map(entity);
    }
    public async Task<bool> UpdateAsync(Guid id, UpdateUniversityRequest request)
    {
        var entity = await _repository.GetByIdAsync(id); if (entity is null) return false;
        entity.Name = request.Name; entity.ShortName = request.ShortName; entity.NameEn = request.NameEn; entity.Address = request.Address; entity.Phone = request.Phone; entity.ContactEmail = request.ContactEmail; entity.Website = request.Website; entity.Timezone = request.Timezone; entity.LogoUrl = request.LogoUrl; entity.PrimaryColor = request.PrimaryColor; entity.UpdatedAt = DateTimeOffset.UtcNow;
        _repository.Update(entity); await _repository.SaveChangesAsync(); return true;
    }
    public Task<bool> DeactivateAsync(Guid id) => SetStatusAsync(id, UniversityStatus.Inactive);
    public Task<bool> ActivateAsync(Guid id) => SetStatusAsync(id, UniversityStatus.Active);
    private async Task<bool> SetStatusAsync(Guid id, UniversityStatus status) { var entity = await _repository.GetByIdAsync(id); if (entity is null) return false; entity.Status = status; entity.UpdatedAt = DateTimeOffset.UtcNow; _repository.Update(entity); await _repository.SaveChangesAsync(); return true; }
    private static UniversityDto Map(University u) => new(u.UniversityId, u.Code, u.Name, u.ShortName, u.NameEn, u.Address, u.Phone, u.ContactEmail, u.Website, u.Subdomain, u.EmailDomain, u.Timezone, u.LogoUrl, u.PrimaryColor, u.Status, u.CreatedAt, u.UpdatedAt);
}
