using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Repositories.Queries;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Implementations;
public class UserService : IUserService
{
    private readonly IUserRepository _userRepository;
    private readonly IGenericRepository<University> _universityRepository;
    private readonly IUniversityAccessContext? _access;
    private readonly ICredentialEmailService? _mail;

    public UserService(IUserRepository userRepository, IGenericRepository<University> universityRepository, IUniversityAccessContext? access = null, ICredentialEmailService? mail = null)
    {
        _userRepository = userRepository;
        _universityRepository = universityRepository;
        _access = access;
        _mail = mail;
    }

    public async Task<PagedResult<UserDto>> GetAllAsync(UserQueryParameters queryParameters)
    {
        if (_access?.IsSystemAdministrator == true && queryParameters.Role.HasValue && queryParameters.Role != LearnAble.BE.Services.Enums.UserRole.Staff)
        {
            throw new AccessDeniedException("System administrators can only manage Staff accounts.");
        }

        var filter = new UserFilter
        {
            SearchTerm = queryParameters.SearchTerm,
            Role = _access?.IsSystemAdministrator == true ? UserRole.Staff : LearnAble.BE.Services.Mappings.EnumMapping.ToPersistence(queryParameters.Role),
            Status = LearnAble.BE.Services.Mappings.EnumMapping.ToPersistence(queryParameters.Status),
            UniversityId = queryParameters.UniversityId,
            SortBy = queryParameters.SortBy,
            PageNumber = queryParameters.PageNumber,
            PageSize = queryParameters.PageSize
        };
        var page = await _userRepository.GetPageAsync(filter);
        return new PagedResult<UserDto>
        {
            Items = page.Items.Select(MapToDto).ToList(),
            PageNumber = queryParameters.PageNumber,
            PageSize = queryParameters.PageSize,
            TotalCount = page.TotalCount
        };
    }

    public async Task<UserDto?> GetByIdAsync(Guid id)
    {
        var user = await _userRepository.GetByIdAsync(id);
        return user is null ? null : MapToDto(user);
    }

    public async Task<UserDto> CreateAsync(CreateUserRequest request)
    {
        EnsureManagedRole(LearnAble.BE.Services.Mappings.EnumMapping.ToPersistence(request.Role));
        if (_access is { IsSystemAdministrator: false } && request.UniversityId != Guid.Empty && request.UniversityId != _access.UniversityId)
        {
            throw new AccessDeniedException("Staff can only create users in their university.");
        }
        if (_access?.IsSystemAdministrator == true && request.UniversityId == Guid.Empty)
        {
            throw new InvalidRequestException("UniversityId is required when creating Staff.");
        }
        if (request.UniversityId != Guid.Empty)
        {
            var university = await _universityRepository.GetByIdAsync(request.UniversityId);
            if (university is null)
            {
                throw new EntityNotFoundException("University", request.UniversityId);
            }
            if (university.Status != UniversityStatus.Active)
            {
                throw new InvalidRequestException("Activate the university before creating an account.");
            }
        }

        var existing = await _userRepository.FindAsync(u => u.Email.ToLower() == request.Email.ToLower());
        if (existing.Any())
        {
            throw new DuplicateEmailException(request.Email);
        }

        var existingCode = await _userRepository.FindAsync(u => u.UserCode == request.UserCode);
        if (existingCode.Any())
        {
            throw new DuplicateUserCodeException(request.UserCode);
        }

        var password = GeneratedPassword.Create();
        var user = new AppUser
        {
            UniversityId = request.UniversityId,
            FullName = request.FullName,
            DateOfBirth = request.DateOfBirth,
            Gender = request.Gender,
            Phone = request.Phone,
            Email = request.Email,
            UserCode = request.UserCode,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
            MustChangePassword = false,
            Role = LearnAble.BE.Services.Mappings.EnumMapping.ToPersistence(request.Role),
            Status = UserStatus.Active
        };
        await _userRepository.AddAsync(user);
        if (_mail is not null) { _userRepository.AddCredentialEmail(_mail.Create(user, password, "AccountCreated")); }
        try
        {
            await _userRepository.SaveChangesAsync();
        }
        catch (RepositoryException exception)when (exception.Failure == PersistenceFailure.UniqueConstraint)
        {
            if (exception.Constraint?.Contains("user_code", StringComparison.OrdinalIgnoreCase) == true)
            {
                throw new DuplicateUserCodeException(request.UserCode);
            }

            throw new DuplicateEmailException(request.Email);
        }

        return MapToDto(user);
    }

    public async Task<bool> UpdateAsync(Guid id, UpdateUserRequest request)
    {
        var user = await _userRepository.GetByIdAsync(id);
        if (user is null)
        {
            return false;
        }

        EnsureManagedRole(user.Role);
        user.FullName = request.FullName;
        user.DateOfBirth = request.DateOfBirth;
        user.Gender = request.Gender;
        user.Phone = request.Phone;
        user.UpdatedAt = DateTimeOffset.UtcNow;
        user.Revision = Guid.NewGuid();
        await _userRepository.SaveChangesAsync();
        return true;
    }

    private void EnsureManagedRole(UserRole role)
    {
        // Offline fixtures omit access; HTTP always registers the scoped access context.
        if (_access is null)
        {
            return;
        }

        var allowed = _access.IsSystemAdministrator
            ? role == UserRole.Staff
            : role is UserRole.Student or UserRole.Lecturer or UserRole.Examiner;
        if (!allowed)
        {
            throw new AccessDeniedException("Admin manages Staff; Staff manages Student, Lecturer and Examiner accounts.");
        }
    }

    private static UserDto MapToDto(AppUser user)
    {
        return new(
            user.UserId,
            user.UniversityId,
            user.UserCode,
            user.Email,
            user.FullName,
            user.Phone,
            user.DateOfBirth,
            user.Gender,
            LearnAble.BE.Services.Mappings.EnumMapping.ToContract(user.Role),
            LearnAble.BE.Services.Mappings.EnumMapping.ToContract(user.Status),
            user.CreatedAt,
            user.UpdatedAt,
            user.Revision
        );
    }
}
