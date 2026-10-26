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
    public UserService(IUserRepository userRepository, IGenericRepository<University> universityRepository)
    {
        _userRepository = userRepository;
        _universityRepository = universityRepository;
    }

    public async Task<PagedResult<UserDto>> GetAllAsync(UserQueryParameters queryParameters)
    {
        var filter = new UserFilter
        {
            SearchTerm = queryParameters.SearchTerm,
            Role = LearnAble.BE.Services.Mappings.EnumMapping.ToPersistence(queryParameters.Role),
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
        if (request.UniversityId != Guid.Empty && await _universityRepository.GetByIdAsync(request.UniversityId)is null)
        {
            throw new EntityNotFoundException("University", request.UniversityId);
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

        var user = new AppUser
        {
            UniversityId = request.UniversityId,
            FullName = request.FullName,
            DateOfBirth = request.DateOfBirth,
            Gender = request.Gender,
            Phone = request.Phone,
            Email = request.Email,
            UserCode = request.UserCode,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
            Role = LearnAble.BE.Services.Mappings.EnumMapping.ToPersistence(request.Role),
            Status = UserStatus.Active
        };
        await _userRepository.AddAsync(user);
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

        user.FullName = request.FullName;
        user.DateOfBirth = request.DateOfBirth;
        user.Gender = request.Gender;
        user.Phone = request.Phone;
        user.UpdatedAt = DateTimeOffset.UtcNow;
        _userRepository.Update(user);
        await _userRepository.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeactivateAsync(Guid id)
    {
        var user = await _userRepository.GetByIdAsync(id);
        if (user is null)
        {
            return false;
        }

        user.Status = UserStatus.Inactive;
        user.UpdatedAt = DateTimeOffset.UtcNow;
        _userRepository.Update(user);
        await _userRepository.SaveChangesAsync();
        return true;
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
            user.UpdatedAt
        );
    }
}
