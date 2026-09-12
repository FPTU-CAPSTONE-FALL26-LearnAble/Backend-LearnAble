using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Services.Implementations;

public class SpecializationService : ISpecializationService
{
    private const string EntityName = "Specialization";

    private readonly IGenericRepository<Specialization> _specializationRepository;
    private readonly IGenericRepository<Major> _majorRepository;

    public SpecializationService(
        IGenericRepository<Specialization> specializationRepository,
        IGenericRepository<Major> majorRepository)
    {
        _specializationRepository = specializationRepository;
        _majorRepository = majorRepository;
    }

    public async Task<PagedResult<SpecializationDto>> GetAllAsync(SpecializationQueryParameters queryParameters)
    {
        var query = _specializationRepository.GetQueryable();

        // ---- Search: Code or Name ----
        if (!string.IsNullOrWhiteSpace(queryParameters.SearchTerm))
        {
            var term = queryParameters.SearchTerm.Trim().ToLower();
            query = query.Where(s =>
                s.SpecializationCode.ToLower().Contains(term) ||
                s.SpecializationName.ToLower().Contains(term));
        }

        // ---- Filter ----
        if (queryParameters.MajorId.HasValue)
        {
            query = query.Where(s => s.MajorId == queryParameters.MajorId.Value);
        }
        if (queryParameters.IsActive.HasValue)
        {
            query = query.Where(s => s.IsActive == queryParameters.IsActive.Value);
        }

        // ---- Sort: prefix "-" for descending ----
        var sortInput = string.IsNullOrWhiteSpace(queryParameters.SortBy) ? "SpecializationCode" : queryParameters.SortBy.Trim();
        var isDescending = sortInput.StartsWith('-');
        var sortField = (isDescending ? sortInput[1..] : sortInput).ToLower();

        query = sortField switch
        {
            "specializationname" => isDescending
                ? query.OrderByDescending(s => s.SpecializationName)
                : query.OrderBy(s => s.SpecializationName),
            "createdat" => isDescending
                ? query.OrderByDescending(s => s.CreatedAt)
                : query.OrderBy(s => s.CreatedAt),
            _ => isDescending
                ? query.OrderByDescending(s => s.SpecializationCode)
                : query.OrderBy(s => s.SpecializationCode)
        };

        // ---- Paging ----
        var totalCount = await query.CountAsync();

        var items = await query
            .Skip((queryParameters.PageNumber - 1) * queryParameters.PageSize)
            .Take(queryParameters.PageSize)
            .ToListAsync();

        return new PagedResult<SpecializationDto>
        {
            Items = items.Select(MapToDto).ToList(),
            PageNumber = queryParameters.PageNumber,
            PageSize = queryParameters.PageSize,
            TotalCount = totalCount
        };
    }

    public async Task<SpecializationDto?> GetByIdAsync(Guid id)
    {
        var specialization = await _specializationRepository.GetByIdAsync(id);
        return specialization is null ? null : MapToDto(specialization);
    }

    public async Task<SpecializationDto> CreateAsync(CreateSpecializationRequest request)
    {
        var major = await _majorRepository.GetByIdAsync(request.MajorId);
        if (major is null)
            throw new EntityNotFoundException("Major", request.MajorId);

        // The unique constraint is (major_id, specialization_code): the same code
        // is allowed under a different major.
        var existing = await _specializationRepository.FindAsync(s =>
            s.MajorId == request.MajorId
            && s.SpecializationCode.ToLower() == request.SpecializationCode.ToLower());
        if (existing.Any())
            throw new DuplicateCodeException(EntityName, request.SpecializationCode);

        var specialization = new Specialization
        {
            MajorId = request.MajorId,
            SpecializationCode = request.SpecializationCode,
            SpecializationName = request.SpecializationName,
            Description = request.Description,
            IsActive = true
        };

        await _specializationRepository.AddAsync(specialization);
        try
        {
            await _specializationRepository.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            throw new DuplicateCodeException(EntityName, request.SpecializationCode);
        }

        return MapToDto(specialization);
    }

    public async Task<bool> UpdateAsync(Guid id, UpdateSpecializationRequest request)
    {
        var specialization = await _specializationRepository.GetByIdAsync(id);
        if (specialization is null) return false;

        specialization.SpecializationName = request.SpecializationName;
        specialization.Description = request.Description;
        specialization.UpdatedAt = DateTimeOffset.UtcNow;

        _specializationRepository.Update(specialization);
        await _specializationRepository.SaveChangesAsync();
        return true;
    }

    public Task<bool> DeactivateAsync(Guid id) => SetActiveAsync(id, false);

    public Task<bool> ActivateAsync(Guid id) => SetActiveAsync(id, true);

    private async Task<bool> SetActiveAsync(Guid id, bool isActive)
    {
        var specialization = await _specializationRepository.GetByIdAsync(id);
        if (specialization is null) return false;

        specialization.IsActive = isActive;
        specialization.UpdatedAt = DateTimeOffset.UtcNow;

        _specializationRepository.Update(specialization);
        await _specializationRepository.SaveChangesAsync();
        return true;
    }

    private static SpecializationDto MapToDto(Specialization specialization) => new(
        specialization.SpecializationId, specialization.MajorId, specialization.SpecializationCode,
        specialization.SpecializationName, specialization.Description, specialization.IsActive,
        specialization.CreatedAt, specialization.UpdatedAt);
}
