using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Services.Implementations;

public class LecturerProfileService : ILecturerProfileService
{
    private const string EntityName = "Lecturer profile";

    private readonly IGenericRepository<LecturerProfile> _profileRepository;
    private readonly IGenericRepository<AppUser> _userRepository;
    private readonly IGenericRepository<Department> _departmentRepository;

    public LecturerProfileService(
        IGenericRepository<LecturerProfile> profileRepository,
        IGenericRepository<AppUser> userRepository,
        IGenericRepository<Department> departmentRepository)
    {
        _profileRepository = profileRepository;
        _userRepository = userRepository;
        _departmentRepository = departmentRepository;
    }

    public async Task<PagedResult<LecturerProfileDto>> GetAllAsync(LecturerProfileQueryParameters queryParameters)
    {
        var query = _profileRepository.GetQueryable();

        // ---- Search: AcademicRank or OfficeRoom ----
        if (!string.IsNullOrWhiteSpace(queryParameters.SearchTerm))
        {
            var term = queryParameters.SearchTerm.Trim().ToLower();
            query = query.Where(lp =>
                (lp.AcademicRank != null && lp.AcademicRank.ToLower().Contains(term)) ||
                (lp.OfficeRoom != null && lp.OfficeRoom.ToLower().Contains(term)));
        }

        // ---- Filter ----
        if (queryParameters.UserId.HasValue)
        {
            query = query.Where(lp => lp.UserId == queryParameters.UserId.Value);
        }
        if (queryParameters.DepartmentId.HasValue)
        {
            query = query.Where(lp => lp.DepartmentId == queryParameters.DepartmentId.Value);
        }

        // ---- Sort: prefix "-" for descending ----
        var sortInput = string.IsNullOrWhiteSpace(queryParameters.SortBy) ? "CreatedAt" : queryParameters.SortBy.Trim();
        var isDescending = sortInput.StartsWith('-');
        var sortField = (isDescending ? sortInput[1..] : sortInput).ToLower();

        query = sortField switch
        {
            "academicrank" => isDescending
                ? query.OrderByDescending(lp => lp.AcademicRank)
                : query.OrderBy(lp => lp.AcademicRank),
            "hiredate" => isDescending
                ? query.OrderByDescending(lp => lp.HireDate)
                : query.OrderBy(lp => lp.HireDate),
            _ => isDescending
                ? query.OrderByDescending(lp => lp.CreatedAt)
                : query.OrderBy(lp => lp.CreatedAt)
        };

        // ---- Paging ----
        var totalCount = await query.CountAsync();

        var items = await query
            .Skip((queryParameters.PageNumber - 1) * queryParameters.PageSize)
            .Take(queryParameters.PageSize)
            .ToListAsync();

        return new PagedResult<LecturerProfileDto>
        {
            Items = items.Select(MapToDto).ToList(),
            PageNumber = queryParameters.PageNumber,
            PageSize = queryParameters.PageSize,
            TotalCount = totalCount
        };
    }

    public async Task<LecturerProfileDto?> GetByIdAsync(Guid id)
    {
        var profile = await _profileRepository.GetByIdAsync(id);
        return profile is null ? null : MapToDto(profile);
    }

    public async Task<LecturerProfileDto> CreateAsync(CreateLecturerProfileRequest request)
    {
        var user = await _userRepository.GetByIdAsync(request.UserId);
        if (user is null)
            throw new EntityNotFoundException("User", request.UserId);

        // The composite FK (user_id, user_role) -> app_user(user_id, role) only resolves
        // for a user whose real role is Lecturer.
        if (user.Role != UserRole.Lecturer)
            throw new InvalidRequestException($"User '{request.UserId}' is not a lecturer.");

        // user_id is UNIQUE: one profile per lecturer.
        var existing = await _profileRepository.FindAsync(lp => lp.UserId == request.UserId);
        if (existing.Any())
            throw new DuplicateProfileException(EntityName, request.UserId);

        await EnsureDepartmentExistsAsync(request.DepartmentId);

        var profile = new LecturerProfile
        {
            UserId = request.UserId,
            UserRole = UserRole.Lecturer,
            DepartmentId = request.DepartmentId,
            AcademicRank = request.AcademicRank,
            OfficeRoom = request.OfficeRoom,
            HireDate = request.HireDate,
            Bio = request.Bio
        };

        await _profileRepository.AddAsync(profile);
        try
        {
            await _profileRepository.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            throw new DuplicateProfileException(EntityName, request.UserId);
        }

        return MapToDto(profile);
    }

    public async Task<bool> UpdateAsync(Guid id, UpdateLecturerProfileRequest request)
    {
        var profile = await _profileRepository.GetByIdAsync(id);
        if (profile is null) return false;

        await EnsureDepartmentExistsAsync(request.DepartmentId);

        profile.DepartmentId = request.DepartmentId;
        profile.AcademicRank = request.AcademicRank;
        profile.OfficeRoom = request.OfficeRoom;
        profile.HireDate = request.HireDate;
        profile.Bio = request.Bio;
        profile.UpdatedAt = DateTimeOffset.UtcNow;

        _profileRepository.Update(profile);
        await _profileRepository.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        var profile = await _profileRepository.GetByIdAsync(id);
        if (profile is null) return false;

        _profileRepository.Remove(profile);
        await _profileRepository.SaveChangesAsync();
        return true;
    }

    private async Task EnsureDepartmentExistsAsync(Guid? departmentId)
    {
        if (!departmentId.HasValue) return;

        var department = await _departmentRepository.GetByIdAsync(departmentId.Value);
        if (department is null)
            throw new EntityNotFoundException("Department", departmentId.Value);
    }

    private static LecturerProfileDto MapToDto(LecturerProfile profile) => new(
        profile.LecturerProfileId, profile.UserId, profile.UserRole, profile.DepartmentId,
        profile.AcademicRank, profile.OfficeRoom, profile.HireDate, profile.Bio,
        profile.CreatedAt, profile.UpdatedAt);
}
