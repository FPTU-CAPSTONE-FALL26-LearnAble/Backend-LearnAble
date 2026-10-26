using LearnAble.BE.Services.Validation;
using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Repositories.Queries;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Implementations;
public class StudentProfileService : IStudentProfileService
{
    private const string EntityName = "Student profile";
    private readonly IStudentProfileRepository _profileRepository;
    private readonly IGenericRepository<AppUser> _userRepository;
    private readonly IGenericRepository<Major> _majorRepository;
    private readonly IGenericRepository<Curriculum> _curriculumRepository;
    public StudentProfileService(
        IStudentProfileRepository profileRepository,
        IGenericRepository<AppUser> userRepository,
        IGenericRepository<Major> majorRepository,
        IGenericRepository<Curriculum> curriculumRepository
    )
    {
        _profileRepository = profileRepository;
        _userRepository = userRepository;
        _majorRepository = majorRepository;
        _curriculumRepository = curriculumRepository;
    }

    public async Task<PagedResult<StudentProfileDto>> GetAllAsync(StudentProfileQueryParameters queryParameters)
    {
        var filter = new StudentProfileFilter
        {
            UserId = queryParameters.UserId,
            MajorId = queryParameters.MajorId,
            CurriculumId = queryParameters.CurriculumId,
            EnrollmentStatus = LearnAble.BE.Services.Mappings.EnumMapping.ToPersistence(queryParameters.EnrollmentStatus),
            IntakeYear = queryParameters.IntakeYear,
            SortBy = queryParameters.SortBy,
            PageNumber = queryParameters.PageNumber,
            PageSize = queryParameters.PageSize
        };
        var page = await _profileRepository.GetPageAsync(filter);
        return new PagedResult<StudentProfileDto>
        {
            Items = page.Items.Select(MapToDto).ToList(),
            PageNumber = queryParameters.PageNumber,
            PageSize = queryParameters.PageSize,
            TotalCount = page.TotalCount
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
        {
            throw new EntityNotFoundException("User", request.UserId);
        }

        // The composite FK (user_id, user_role) -> app_user(user_id, role) only resolves
        // for a user whose real role is Student.
        if (user.Role != UserRole.Student)
        {
            throw new InvalidRequestException($"User '{request.UserId}' is not a student.");
        }

        // user_id is UNIQUE: one profile per student.
        var existing = await _profileRepository.FindAsync(sp => sp.UserId == request.UserId);
        if (existing.Any())
        {
            throw new DuplicateProfileException(EntityName, request.UserId);
        }

        var major = await _majorRepository.GetByIdAsync(request.MajorId);
        if (major is null)
        {
            throw new EntityNotFoundException("Major", request.MajorId);
        }

        var curriculum = await _curriculumRepository.GetByIdAsync(request.CurriculumId);
        if (curriculum is null)
        {
            throw new EntityNotFoundException("Curriculum", request.CurriculumId);
        }

        if (curriculum.MajorId != request.MajorId)
        {
            throw new InvalidRequestException("Curriculum must belong to the selected major.");
        }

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
        catch (RepositoryException exception)when (exception.Failure == PersistenceFailure.UniqueConstraint)
        {
            throw new DuplicateProfileException(EntityName, request.UserId);
        }

        return MapToDto(profile);
    }

    public async Task<bool> UpdateAsync(Guid id, UpdateStudentProfileRequest request)
    {
        var profile = await _profileRepository.GetByIdAsync(id);
        if (profile is null)
        {
            return false;
        }

        profile.CurrentSemester = request.CurrentSemester;
        profile.UpdatedAt = DateTimeOffset.UtcNow;
        _profileRepository.Update(profile);
        await _profileRepository.SaveChangesAsync();
        return true;
    }

    public async Task<bool> ChangeEnrollmentStatusAsync(Guid id, LearnAble.BE.Services.Enums.EnrollmentStatus status)
    {
        var profile = await _profileRepository.GetByIdAsync(id);
        if (profile is null)
        {
            return false;
        }

        profile.EnrollmentStatus = LearnAble.BE.Services.Mappings.EnumMapping.ToPersistence(status);
        profile.UpdatedAt = DateTimeOffset.UtcNow;
        _profileRepository.Update(profile);
        await _profileRepository.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        var profile = await _profileRepository.GetByIdAsync(id);
        if (profile is null)
        {
            return false;
        }

        _profileRepository.Remove(profile);
        await _profileRepository.SaveChangesAsync();
        return true;
    }

    public async Task<StudentPreferencesDto?> GetPreferencesAsync(Guid userId)
    {
        var profile = await _profileRepository.GetByIdAsync(userId);
        return profile is null ? null : new(
            profile.VoiceCode,
            profile.SpeechRate,
            profile.FontSize,
            profile.ZoomPercent,
            LearnAble.BE.Services.Mappings.EnumMapping.ToContract(profile.ContrastTheme),
            LearnAble.BE.Services.Mappings.EnumMapping.ToContract(profile.PreferredInputMethod),
            profile.AudioFeedbackEnabled
        );
    }

    public async Task<bool> UpdatePreferencesAsync(Guid userId, StudentPreferencesDto request)
    {
        StudentPreferencesValidation.Validate(request);
        var profile = await _profileRepository.GetByIdAsync(userId);
        if (profile is null)
        {
            return false;
        }

        profile.VoiceCode = string.IsNullOrWhiteSpace(request.VoiceCode) ? null : request.VoiceCode.Trim();
        profile.SpeechRate = request.SpeechRate;
        profile.FontSize = request.FontSize;
        profile.ZoomPercent = request.ZoomPercent;
        profile.ContrastTheme = LearnAble.BE.Services.Mappings.EnumMapping.ToPersistence(request.ContrastTheme);
        profile.PreferredInputMethod = LearnAble.BE.Services.Mappings.EnumMapping.ToPersistence(request.PreferredInputMethod);
        profile.AudioFeedbackEnabled = request.AudioFeedbackEnabled;
        profile.UpdatedAt = DateTimeOffset.UtcNow;
        _profileRepository.Update(profile);
        await _profileRepository.SaveChangesAsync();
        return true;
    }

    private static StudentProfileDto MapToDto(StudentProfile profile)
    {
        return new(
            profile.UserId,
            LearnAble.BE.Services.Mappings.EnumMapping.ToContract(profile.UserRole),
            profile.MajorId,
            profile.CurriculumId,
            profile.IntakeYear,
            profile.CurrentSemester,
            LearnAble.BE.Services.Mappings.EnumMapping.ToContract(profile.EnrollmentStatus),
            profile.CreatedAt,
            profile.UpdatedAt,
            profile.VoiceCode,
            profile.SpeechRate,
            profile.FontSize,
            profile.ZoomPercent,
            LearnAble.BE.Services.Mappings.EnumMapping.ToContract(profile.ContrastTheme),
            LearnAble.BE.Services.Mappings.EnumMapping.ToContract(profile.PreferredInputMethod),
            profile.AudioFeedbackEnabled
        );
    }
}
