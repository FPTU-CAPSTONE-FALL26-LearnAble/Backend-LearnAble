using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Services.Implementations;

public class CourseSectionService : ICourseSectionService
{
    private const string EntityName = "CourseSection";

    private readonly IGenericRepository<CourseSection> _sectionRepository;
    private readonly IGenericRepository<Subject> _subjectRepository;
    private readonly IGenericRepository<Semester> _semesterRepository;
    private readonly IGenericRepository<AppUser> _userRepository;

    public CourseSectionService(
        IGenericRepository<CourseSection> sectionRepository,
        IGenericRepository<Subject> subjectRepository,
        IGenericRepository<Semester> semesterRepository,
        IGenericRepository<AppUser> userRepository)
    {
        _sectionRepository = sectionRepository;
        _subjectRepository = subjectRepository;
        _semesterRepository = semesterRepository;
        _userRepository = userRepository;
    }

    public async Task<PagedResult<CourseSectionDto>> GetAllAsync(CourseSectionQueryParameters queryParameters)
    {
        var query = _sectionRepository.GetQueryable();

        // ---- Search: SectionCode ----
        if (!string.IsNullOrWhiteSpace(queryParameters.SearchTerm))
        {
            var term = queryParameters.SearchTerm.Trim().ToLower();
            query = query.Where(cs => cs.SectionCode.ToLower().Contains(term));
        }

        // ---- Filter ----
        if (queryParameters.SubjectId.HasValue)
        {
            query = query.Where(cs => cs.SubjectId == queryParameters.SubjectId.Value);
        }
        if (queryParameters.SemesterId.HasValue)
        {
            query = query.Where(cs => cs.SemesterId == queryParameters.SemesterId.Value);
        }
        if (queryParameters.LecturerId.HasValue)
        {
            query = query.Where(cs => cs.LecturerId == queryParameters.LecturerId.Value);
        }
        if (queryParameters.Status.HasValue)
        {
            query = query.Where(cs => cs.Status == queryParameters.Status.Value);
        }

        // ---- Sort: prefix "-" for descending ----
        var sortInput = string.IsNullOrWhiteSpace(queryParameters.SortBy) ? "SectionCode" : queryParameters.SortBy.Trim();
        var isDescending = sortInput.StartsWith('-');
        var sortField = (isDescending ? sortInput[1..] : sortInput).ToLower();

        query = sortField switch
        {
            "capacity" => isDescending
                ? query.OrderByDescending(cs => cs.Capacity)
                : query.OrderBy(cs => cs.Capacity),
            "createdat" => isDescending
                ? query.OrderByDescending(cs => cs.CreatedAt)
                : query.OrderBy(cs => cs.CreatedAt),
            _ => isDescending
                ? query.OrderByDescending(cs => cs.SectionCode)
                : query.OrderBy(cs => cs.SectionCode)
        };

        // ---- Paging ----
        var totalCount = await query.CountAsync();

        var items = await query
            .Skip((queryParameters.PageNumber - 1) * queryParameters.PageSize)
            .Take(queryParameters.PageSize)
            .ToListAsync();

        return new PagedResult<CourseSectionDto>
        {
            Items = items.Select(MapToDto).ToList(),
            PageNumber = queryParameters.PageNumber,
            PageSize = queryParameters.PageSize,
            TotalCount = totalCount
        };
    }

    public async Task<CourseSectionDto?> GetByIdAsync(Guid id)
    {
        var section = await _sectionRepository.GetByIdAsync(id);
        return section is null ? null : MapToDto(section);
    }

    public async Task<CourseSectionDto> CreateAsync(CreateCourseSectionRequest request)
    {
        var subject = await _subjectRepository.GetByIdAsync(request.SubjectId);
        if (subject is null)
            throw new EntityNotFoundException("Subject", request.SubjectId);

        var semester = await _semesterRepository.GetByIdAsync(request.SemesterId);
        if (semester is null)
            throw new EntityNotFoundException("Semester", request.SemesterId);

        await EnsureLecturerIsAssignableAsync(request.LecturerId);

        // Unique is (semester_id, section_code): the same code may repeat in another semester.
        var existing = await _sectionRepository.FindAsync(cs =>
            cs.SemesterId == request.SemesterId
            && cs.SectionCode.ToLower() == request.SectionCode.ToLower());
        if (existing.Any())
            throw new DuplicateCodeException(EntityName, request.SectionCode);

        var section = new CourseSection
        {
            SubjectId = request.SubjectId,
            SemesterId = request.SemesterId,
            LecturerId = request.LecturerId,
            LecturerRole = UserRole.Lecturer,
            SectionCode = request.SectionCode,
            Capacity = request.Capacity,
            Status = CourseSectionStatus.Open
        };

        await _sectionRepository.AddAsync(section);
        try
        {
            await _sectionRepository.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            throw new DuplicateCodeException(EntityName, request.SectionCode);
        }

        return MapToDto(section);
    }

    public async Task<bool> UpdateAsync(Guid id, UpdateCourseSectionRequest request)
    {
        var section = await _sectionRepository.GetByIdAsync(id);
        if (section is null) return false;

        await EnsureLecturerIsAssignableAsync(request.LecturerId);

        section.LecturerId = request.LecturerId;
        section.LecturerRole = UserRole.Lecturer;
        section.Capacity = request.Capacity;

        _sectionRepository.Update(section);
        await _sectionRepository.SaveChangesAsync();
        return true;
    }

    public Task<bool> OpenAsync(Guid id) => SetStatusAsync(id, CourseSectionStatus.Open);

    public Task<bool> CloseAsync(Guid id) => SetStatusAsync(id, CourseSectionStatus.Closed);

    public Task<bool> CancelAsync(Guid id) => SetStatusAsync(id, CourseSectionStatus.Cancelled);

    private async Task<bool> SetStatusAsync(Guid id, CourseSectionStatus status)
    {
        var section = await _sectionRepository.GetByIdAsync(id);
        if (section is null) return false;

        section.Status = status;

        _sectionRepository.Update(section);
        await _sectionRepository.SaveChangesAsync();
        return true;
    }

    // The composite FK (lecturer_id, lecturer_role) -> app_user(user_id, role) only resolves
    // for a user whose real role is Lecturer, so reject anyone else before hitting the database.
    private async Task EnsureLecturerIsAssignableAsync(Guid? lecturerId)
    {
        if (!lecturerId.HasValue) return;

        var lecturer = await _userRepository.GetByIdAsync(lecturerId.Value);
        if (lecturer is null)
            throw new EntityNotFoundException("Lecturer", lecturerId.Value);

        if (lecturer.Role != UserRole.Lecturer)
            throw new InvalidRequestException($"User '{lecturerId.Value}' is not a lecturer.");
    }

    private static CourseSectionDto MapToDto(CourseSection section) => new(
        section.SectionId, section.SubjectId, section.SemesterId, section.LecturerId,
        section.LecturerRole, section.SectionCode, section.Capacity, section.Status, section.CreatedAt);
}
