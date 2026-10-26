using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Repositories.Queries;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Implementations;
public class CurriculumService : ICurriculumService
{
    private const string EntityName = "Curriculum";
    private readonly ICurriculumRepository _curriculumRepository;
    private readonly IGenericRepository<Major> _majorRepository;
    public CurriculumService(ICurriculumRepository curriculumRepository, IGenericRepository<Major> majorRepository)
    {
        _curriculumRepository = curriculumRepository;
        _majorRepository = majorRepository;
    }

    public async Task<PagedResult<CurriculumDto>> GetAllAsync(CurriculumQueryParameters queryParameters)
    {
        var filter = new CurriculumFilter
        {
            SearchTerm = queryParameters.SearchTerm,
            MajorId = queryParameters.MajorId,
            Status = LearnAble.BE.Services.Mappings.EnumMapping.ToPersistence(queryParameters.Status),
            IntakeYear = queryParameters.IntakeYear,
            SortBy = queryParameters.SortBy,
            PageNumber = queryParameters.PageNumber,
            PageSize = queryParameters.PageSize
        };
        var page = await _curriculumRepository.GetPageAsync(filter);
        return new PagedResult<CurriculumDto>
        {
            Items = page.Items.Select(MapToDto).ToList(),
            PageNumber = queryParameters.PageNumber,
            PageSize = queryParameters.PageSize,
            TotalCount = page.TotalCount
        };
    }

    public async Task<CurriculumDto?> GetByIdAsync(Guid id)
    {
        var curriculum = await _curriculumRepository.GetByIdAsync(id);
        return curriculum is null ? null : MapToDto(curriculum);
    }

    public async Task<CurriculumDto> CreateAsync(CreateCurriculumRequest request)
    {
        EnsureEffectiveDatesAreOrdered(request.EffectiveFrom, request.EffectiveTo);
        var major = await _majorRepository.GetByIdAsync(request.MajorId);
        if (major is null)
        {
            throw new EntityNotFoundException("Major", request.MajorId);
        }

        var existing = await _curriculumRepository.FindAsync(c => c.CurriculumCode.ToLower() == request.CurriculumCode.ToLower());
        if (existing.Any())
        {
            throw new DuplicateCodeException(EntityName, request.CurriculumCode);
        }

        var curriculum = new Curriculum
        {
            MajorId = request.MajorId,
            CurriculumCode = request.CurriculumCode,
            CurriculumName = request.CurriculumName,
            Version = request.Version,
            IntakeYear = request.IntakeYear,
            EffectiveFrom = request.EffectiveFrom,
            EffectiveTo = request.EffectiveTo,
            TotalCredits = request.TotalCredits,
            Status = CurriculumStatus.Draft
        };
        await _curriculumRepository.AddAsync(curriculum);
        try
        {
            await _curriculumRepository.SaveChangesAsync();
        }
        catch (RepositoryException exception)when (exception.Failure == PersistenceFailure.UniqueConstraint)
        {
            throw new DuplicateCodeException(EntityName, request.CurriculumCode);
        }

        return MapToDto(curriculum);
    }

    public async Task<bool> UpdateAsync(Guid id, UpdateCurriculumRequest request)
    {
        EnsureEffectiveDatesAreOrdered(request.EffectiveFrom, request.EffectiveTo);
        var curriculum = await _curriculumRepository.GetByIdAsync(id);
        if (curriculum is null)
        {
            return false;
        }

        curriculum.CurriculumName = request.CurriculumName;
        curriculum.Version = request.Version;
        curriculum.EffectiveFrom = request.EffectiveFrom;
        curriculum.EffectiveTo = request.EffectiveTo;
        curriculum.TotalCredits = request.TotalCredits;
        curriculum.UpdatedAt = DateTimeOffset.UtcNow;
        _curriculumRepository.Update(curriculum);
        await _curriculumRepository.SaveChangesAsync();
        return true;
    }

    public async Task<bool> ArchiveAsync(Guid id)
    {
        var curriculum = await _curriculumRepository.GetByIdAsync(id);
        if (curriculum is null)
        {
            return false;
        }

        curriculum.Status = CurriculumStatus.Archived;
        curriculum.UpdatedAt = DateTimeOffset.UtcNow;
        _curriculumRepository.Update(curriculum);
        await _curriculumRepository.SaveChangesAsync();
        return true;
    }

    public async Task<bool> ApproveAsync(Guid id, Guid approvedBy)
    {
        var curriculum = await _curriculumRepository.GetByIdAsync(id);
        if (curriculum is null)
        {
            return false;
        }

        curriculum.Status = CurriculumStatus.Active;
        curriculum.ApprovedBy = approvedBy;
        curriculum.ApprovedAt = DateTimeOffset.UtcNow;
        curriculum.UpdatedAt = DateTimeOffset.UtcNow;
        _curriculumRepository.Update(curriculum);
        await _curriculumRepository.SaveChangesAsync();
        return true;
    }

    // Guards the ck_curriculum_effective_dates check constraint here so a bad range
    // surfaces as 400 instead of a Postgres error the create path would report as a conflict.
    private static void EnsureEffectiveDatesAreOrdered(DateOnly? effectiveFrom, DateOnly? effectiveTo)
    {
        if (effectiveFrom.HasValue && effectiveTo.HasValue && effectiveTo.Value <= effectiveFrom.Value)
        {
            throw new InvalidRequestException("EffectiveTo must be later than EffectiveFrom.");
        }
    }

    private static CurriculumDto MapToDto(Curriculum curriculum)
    {
        return new(
            curriculum.CurriculumId,
            curriculum.MajorId,
            curriculum.CurriculumCode,
            curriculum.CurriculumName,
            curriculum.Version,
            curriculum.IntakeYear,
            curriculum.EffectiveFrom,
            curriculum.EffectiveTo,
            curriculum.TotalCredits,
            LearnAble.BE.Services.Mappings.EnumMapping.ToContract(curriculum.Status),
            curriculum.ApprovedBy,
            curriculum.ApprovedAt,
            curriculum.CreatedAt,
            curriculum.UpdatedAt
        );
    }
}
