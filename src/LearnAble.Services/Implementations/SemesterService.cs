using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Services.Implementations;

public class SemesterService : ISemesterService
{
    private const string EntityName = "Semester";

    private readonly IGenericRepository<Semester> _semesterRepository;
    private readonly IGenericRepository<University> _universityRepository;

    public SemesterService(IGenericRepository<Semester> semesterRepository, IGenericRepository<University> universityRepository)
    {
        _semesterRepository = semesterRepository;
        _universityRepository = universityRepository;
    }

    public async Task<PagedResult<SemesterDto>> GetAllAsync(SemesterQueryParameters queryParameters)
    {
        var query = _semesterRepository.GetQueryable();

        // ---- Search: Code or Name ----
        if (!string.IsNullOrWhiteSpace(queryParameters.SearchTerm))
        {
            var term = queryParameters.SearchTerm.Trim().ToLower();
            query = query.Where(s =>
                s.SemesterCode.ToLower().Contains(term) ||
                s.SemesterName.ToLower().Contains(term));
        }

        // ---- Filter ----
        if (queryParameters.Status.HasValue)
        {
            query = query.Where(s => s.Status == queryParameters.Status.Value);
        }
        if (!string.IsNullOrWhiteSpace(queryParameters.AcademicYear))
        {
            var academicYear = queryParameters.AcademicYear.Trim();
            query = query.Where(s => s.AcademicYear == academicYear);
        }
        if (queryParameters.UniversityId.HasValue) query = query.Where(s => s.UniversityId == queryParameters.UniversityId.Value);

        // ---- Sort: prefix "-" for descending ----
        var sortInput = string.IsNullOrWhiteSpace(queryParameters.SortBy) ? "StartDate" : queryParameters.SortBy.Trim();
        var isDescending = sortInput.StartsWith('-');
        var sortField = (isDescending ? sortInput[1..] : sortInput).ToLower();

        query = sortField switch
        {
            "semestercode" => isDescending
                ? query.OrderByDescending(s => s.SemesterCode)
                : query.OrderBy(s => s.SemesterCode),
            "semestername" => isDescending
                ? query.OrderByDescending(s => s.SemesterName)
                : query.OrderBy(s => s.SemesterName),
            "createdat" => isDescending
                ? query.OrderByDescending(s => s.CreatedAt)
                : query.OrderBy(s => s.CreatedAt),
            _ => isDescending
                ? query.OrderByDescending(s => s.StartDate)
                : query.OrderBy(s => s.StartDate)
        };

        // ---- Paging ----
        var totalCount = await query.CountAsync();

        var items = await query
            .Skip((queryParameters.PageNumber - 1) * queryParameters.PageSize)
            .Take(queryParameters.PageSize)
            .ToListAsync();

        return new PagedResult<SemesterDto>
        {
            Items = items.Select(MapToDto).ToList(),
            PageNumber = queryParameters.PageNumber,
            PageSize = queryParameters.PageSize,
            TotalCount = totalCount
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
        if (request.UniversityId != Guid.Empty && await _universityRepository.GetByIdAsync(request.UniversityId) is null) throw new EntityNotFoundException("University", request.UniversityId);

        var existing = await _semesterRepository.FindAsync(s =>
            s.SemesterCode.ToLower() == request.SemesterCode.ToLower());
        if (existing.Any())
            throw new DuplicateCodeException(EntityName, request.SemesterCode);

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
        catch (DbUpdateException)
        {
            throw new DuplicateCodeException(EntityName, request.SemesterCode);
        }

        return MapToDto(semester);
    }

    public async Task<bool> UpdateAsync(Guid id, UpdateSemesterRequest request)
    {
        EnsureDatesAreOrdered(request.StartDate, request.EndDate);

        var semester = await _semesterRepository.GetByIdAsync(id);
        if (semester is null) return false;

        semester.SemesterName = request.SemesterName;
        semester.AcademicYear = request.AcademicYear;
        semester.StartDate = request.StartDate;
        semester.EndDate = request.EndDate;
        semester.UpdatedAt = DateTimeOffset.UtcNow;

        _semesterRepository.Update(semester);
        await _semesterRepository.SaveChangesAsync();
        return true;
    }

    public Task<bool> StartAsync(Guid id) => SetStatusAsync(id, SemesterStatus.Ongoing);

    public Task<bool> CloseAsync(Guid id) => SetStatusAsync(id, SemesterStatus.Closed);

    private async Task<bool> SetStatusAsync(Guid id, SemesterStatus status)
    {
        var semester = await _semesterRepository.GetByIdAsync(id);
        if (semester is null) return false;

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
            throw new InvalidRequestException("EndDate must be later than StartDate.");
    }

    private static SemesterDto MapToDto(Semester semester) => new(
        semester.SemesterId, semester.UniversityId, semester.SemesterCode, semester.SemesterName, semester.AcademicYear,
        semester.StartDate, semester.EndDate, semester.Status, semester.CreatedAt, semester.UpdatedAt);
}
