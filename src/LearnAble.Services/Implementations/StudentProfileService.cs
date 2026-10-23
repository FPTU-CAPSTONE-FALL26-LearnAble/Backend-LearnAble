using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Services.Implementations;

public class StudentProfileService : IStudentProfileService
{
    private const string EntityName = "Student profile";

    private readonly IGenericRepository<StudentProfile> _profileRepository;
    private readonly IGenericRepository<AppUser> _userRepository;
    private readonly IGenericRepository<Major> _majorRepository;
    private readonly IGenericRepository<Curriculum> _curriculumRepository;

    public StudentProfileService(
        IGenericRepository<StudentProfile> profileRepository,
        IGenericRepository<AppUser> userRepository,
        IGenericRepository<Major> majorRepository,
        IGenericRepository<Curriculum> curriculumRepository)
    {
        _profileRepository = profileRepository;
        _userRepository = userRepository;
        _majorRepository = majorRepository;
        _curriculumRepository = curriculumRepository;
    }

    public async Task<PagedResult<StudentProfileDto>> GetAllAsync(StudentProfileQueryParameters queryParameters)
    {
        var query = _profileRepository.GetQueryable();

        // ---- Filter ----
        if (queryParameters.UserId.HasValue)
        {
            query = query.Where(sp => sp.UserId == queryParameters.UserId.Value);
        }
        if (queryParameters.MajorId.HasValue)
        {
            query = query.Where(sp => sp.MajorId == queryParameters.MajorId.Value);
        }
        if (queryParameters.CurriculumId.HasValue)
        {
            query = query.Where(sp => sp.CurriculumId == queryParameters.CurriculumId.Value);
        }
        if (queryParameters.EnrollmentStatus.HasValue)
        {
            query = query.Where(sp => sp.EnrollmentStatus == queryParameters.EnrollmentStatus.Value);
        }
        if (queryParameters.IntakeYear.HasValue)
        {
            query = query.Where(sp => sp.IntakeYear == queryParameters.IntakeYear.Value);
        }

        // ---- Sort: prefix "-" for descending ----
        var sortInput = string.IsNullOrWhiteSpace(queryParameters.SortBy) ? "CreatedAt" : queryParameters.SortBy.Trim();
        var isDescending = sortInput.StartsWith('-');
        var sortField = (isDescending ? sortInput[1..] : sortInput).ToLower();

        query = sortField switch
        {
            "intakeyear" => isDescending
                ? query.OrderByDescending(sp => sp.IntakeYear)
                : query.OrderBy(sp => sp.IntakeYear),
            "currentsemester" => isDescending
                ? query.OrderByDescending(sp => sp.CurrentSemester)
                : query.OrderBy(sp => sp.CurrentSemester),
            _ => isDescending
                ? query.OrderByDescending(sp => sp.CreatedAt)
                : query.OrderBy(sp => sp.CreatedAt)
        };

        // ---- Paging ----
        var totalCount = await query.CountAsync();

        var items = await query
            .Skip((queryParameters.PageNumber - 1) * queryParameters.PageSize)
            .Take(queryParameters.PageSize)
            .ToListAsync();

        return new PagedResult<StudentProfileDto>
        {
            Items = items.Select(MapToDto).ToList(),
            PageNumber = queryParameters.PageNumber,
            PageSize = queryParameters.PageSize,
            TotalCount = totalCount
        };
    }

    public async Task<StudentProfileDto?> GetByIdAsync(Guid id)
    {
        var profile = await _profileRepository.GetByIdAsync(id);
        return profile is null ? null : MapToDto(profile);
    }

    public async Task<StudentProfileDto> CreateAsync(CreateStudentProfileRequest request)
    {
        var user = await _userRepository.GetByIdAsync(request.UserId);
        if (user is null)
            throw new EntityNotFoundException("User", request.UserId);

        // The composite FK (user_id, user_role) -> app_user(user_id, role) only resolves
        // for a user whose real role is Student.
        if (user.Role != UserRole.Student)
            throw new InvalidRequestException($"User '{request.UserId}' is not a student.");

        // user_id is UNIQUE: one profile per student.
        var existing = await _profileRepository.FindAsync(sp => sp.UserId == request.UserId);
        if (existing.Any())
            throw new DuplicateProfileException(EntityName, request.UserId);

        var major = await _majorRepository.GetByIdAsync(request.MajorId);
        if (major is null)
            throw new EntityNotFoundException("Major", request.MajorId);

        var curriculum = await _curriculumRepository.GetByIdAsync(request.CurriculumId);
        if (curriculum is null)
            throw new EntityNotFoundException("Curriculum", request.CurriculumId);

        if (curriculum.MajorId != request.MajorId)
            throw new InvalidRequestException("Curriculum must belong to the selected major.");

        var profile = new StudentProfile
        {
            UserId = request.UserId,
            UserRole = UserRole.Student,
            MajorId = request.MajorId,
            CurriculumId = request.CurriculumId,
            IntakeYear = request.IntakeYear,
            CurrentSemester = request.CurrentSemester,
            EnrollmentStatus = EnrollmentStatus.Studying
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

    public async Task<bool> UpdateAsync(Guid id, UpdateStudentProfileRequest request)
    {
        var profile = await _profileRepository.GetByIdAsync(id);
        if (profile is null) return false;

        profile.CurrentSemester = request.CurrentSemester;
        profile.UpdatedAt = DateTimeOffset.UtcNow;

        _profileRepository.Update(profile);
        await _profileRepository.SaveChangesAsync();
        return true;
    }

    public async Task<bool> ChangeEnrollmentStatusAsync(Guid id, EnrollmentStatus status)
    {
        var profile = await _profileRepository.GetByIdAsync(id);
        if (profile is null) return false;

        profile.EnrollmentStatus = status;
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

    public async Task<StudentPreferencesDto?> GetPreferencesAsync(Guid userId)
    {
        var profile = await _profileRepository.GetByIdAsync(userId);
        return profile is null ? null : new(profile.VoiceCode, profile.SpeechRate, profile.FontSize,
            profile.ZoomPercent, profile.ContrastTheme, profile.PreferredInputMethod, profile.AudioFeedbackEnabled);
    }

    public async Task<bool> UpdatePreferencesAsync(Guid userId, StudentPreferencesDto request)
    {
        StudentPreferencesValidation.Validate(request);
        var profile = await _profileRepository.GetByIdAsync(userId);
        if (profile is null) return false;
        profile.VoiceCode = string.IsNullOrWhiteSpace(request.VoiceCode) ? null : request.VoiceCode.Trim();
        profile.SpeechRate = request.SpeechRate; profile.FontSize = request.FontSize; profile.ZoomPercent = request.ZoomPercent;
        profile.ContrastTheme = request.ContrastTheme; profile.PreferredInputMethod = request.PreferredInputMethod;
        profile.AudioFeedbackEnabled = request.AudioFeedbackEnabled; profile.UpdatedAt = DateTimeOffset.UtcNow;
        _profileRepository.Update(profile); await _profileRepository.SaveChangesAsync(); return true;
    }

    private static StudentProfileDto MapToDto(StudentProfile profile) => new(
        profile.UserId, profile.UserRole, profile.MajorId,
        profile.CurriculumId, profile.IntakeYear, profile.CurrentSemester,
        profile.EnrollmentStatus, profile.CreatedAt, profile.UpdatedAt,
        profile.VoiceCode, profile.SpeechRate, profile.FontSize, profile.ZoomPercent,
        profile.ContrastTheme, profile.PreferredInputMethod, profile.AudioFeedbackEnabled);
}
