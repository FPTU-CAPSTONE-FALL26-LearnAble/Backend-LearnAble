using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Repositories.Queries;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Implementations;
public class SemesterService : ISemesterService
{
    private const string EntityName = "Semester";
    private readonly ISemesterRepository _semesterRepository;
    private readonly IGenericRepository<University> _universityRepository;
    public SemesterService(ISemesterRepository semesterRepository, IGenericRepository<University> universityRepository)
    {
        _semesterRepository = semesterRepository;
        _universityRepository = universityRepository;
    }

    public async Task<PagedResult<SemesterDto>> GetAllAsync(SemesterQueryParameters queryParameters)
    {
        var filter = new SemesterFilter
        {
            SearchTerm = queryParameters.SearchTerm,
            Status = LearnAble.BE.Services.Mappings.EnumMapping.ToPersistence(queryParameters.Status),
            AcademicYear = queryParameters.AcademicYear,
            UniversityId = queryParameters.UniversityId,
            SortBy = queryParameters.SortBy,
            PageNumber = queryParameters.PageNumber,
            PageSize = queryParameters.PageSize
        };
        var page = await _semesterRepository.GetPageAsync(filter);
        return new PagedResult<SemesterDto>
        {
            Items = page.Items.Select(MapToDto).ToList(),
            PageNumber = queryParameters.PageNumber,
            PageSize = queryParameters.PageSize,
            TotalCount = page.TotalCount
        };
    }

    public async Task<SemesterDto?> GetByIdAsync(Guid id)
    {
        var semester = await _semesterRepository.GetByIdAsync(id);
        return semester is null ? null : MapToDto(semester);
    }

    public async Task<SemesterDto> CreateAsync(CreateSemesterRequest request)
    {
        EnsureDatesAreOrdered(request.StartDate, request.EndDate);
        if (request.UniversityId != Guid.Empty && await _universityRepository.GetByIdAsync(request.UniversityId)is null)
        {
            throw new EntityNotFoundException("University", request.UniversityId);
        }

        var existing = await _semesterRepository.FindAsync(s => s.SemesterCode.ToLower() == request.SemesterCode.ToLower());
        if (existing.Any())
        {
            throw new DuplicateCodeException(EntityName, request.SemesterCode);
        }

        var semester = new Semester
        {
            UniversityId = request.UniversityId,
            SemesterCode = request.SemesterCode,
            SemesterName = request.SemesterName,
            AcademicYear = request.AcademicYear,
            StartDate = request.StartDate,
            EndDate = request.EndDate,
            Status = SemesterStatus.Planned
        };
        await _semesterRepository.AddAsync(semester);
        try
        {
            await _semesterRepository.SaveChangesAsync();
        }
        catch (RepositoryException exception)when (exception.Failure == PersistenceFailure.UniqueConstraint)
        {
            throw new DuplicateCodeException(EntityName, request.SemesterCode);
        }

        return MapToDto(semester);
    }

    public async Task<bool> UpdateAsync(Guid id, UpdateSemesterRequest request)
    {
        EnsureDatesAreOrdered(request.StartDate, request.EndDate);
        var semester = await _semesterRepository.GetByIdAsync(id);
        if (semester is null)
        {
            return false;
        }

        semester.SemesterName = request.SemesterName;
        semester.AcademicYear = request.AcademicYear;
        semester.StartDate = request.StartDate;
        semester.EndDate = request.EndDate;
        semester.UpdatedAt = DateTimeOffset.UtcNow;
        _semesterRepository.Update(semester);
        await _semesterRepository.SaveChangesAsync();
        return true;
    }

    public Task<bool> StartAsync(Guid id)
    {
        return SetStatusAsync(id, SemesterStatus.Ongoing);
    }

    public Task<bool> CloseAsync(Guid id)
    {
        return SetStatusAsync(id, SemesterStatus.Closed);
    }

    private async Task<bool> SetStatusAsync(Guid id, SemesterStatus status)
    {
        var semester = await _semesterRepository.GetByIdAsync(id);
        if (semester is null)
        {
            return false;
        }

        semester.Status = status;
        semester.UpdatedAt = DateTimeOffset.UtcNow;
        _semesterRepository.Update(semester);
        await _semesterRepository.SaveChangesAsync();
        return true;
    }

    // Guards the ck_semester_dates check constraint so a bad range is a 400,
    // not a Postgres error surfacing as something unrelated.
    private static void EnsureDatesAreOrdered(DateOnly startDate, DateOnly endDate)
    {
        if (endDate <= startDate)
        {
            throw new InvalidRequestException("EndDate must be later than StartDate.");
        }
    }

    private static SemesterDto MapToDto(Semester semester)
    {
        return new(
            semester.SemesterId,
            semester.UniversityId,
            semester.SemesterCode,
            semester.SemesterName,
            semester.AcademicYear,
            semester.StartDate,
            semester.EndDate,
            LearnAble.BE.Services.Mappings.EnumMapping.ToContract(semester.Status),
            semester.CreatedAt,
            semester.UpdatedAt
        );
    }
}
