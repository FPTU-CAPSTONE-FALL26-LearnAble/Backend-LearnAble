using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Services.Implementations;

public class UserService : IUserService
{
    private readonly IGenericRepository<AppUser> _userRepository;
    private readonly IGenericRepository<University> _universityRepository;

    public UserService(IGenericRepository<AppUser> userRepository, IGenericRepository<University> universityRepository)
    {
        _userRepository = userRepository;
        _universityRepository = universityRepository;
    }

    public async Task<PagedResult<UserDto>> GetAllAsync(UserQueryParameters queryParameters)
    {
        var query = _userRepository.GetQueryable();

        // ---- Search: FullName or Email ----
        if (!string.IsNullOrWhiteSpace(queryParameters.SearchTerm))
        {
            var term = queryParameters.SearchTerm.Trim().ToLower();
            query = query.Where(u =>
                u.FullName.ToLower().Contains(term) ||
                u.Email.ToLower().Contains(term));
        }

        // ---- Filter ----
        if (queryParameters.Role.HasValue)
        {
            query = query.Where(u => u.Role == queryParameters.Role.Value);
        }
        if (queryParameters.Status.HasValue)
        {
            query = query.Where(u => u.Status == queryParameters.Status.Value);
        }
        if (queryParameters.UniversityId.HasValue) query = query.Where(u => u.UniversityId == queryParameters.UniversityId.Value);

        // ---- Sort: prefix "-" for sorting----
        var sortInput = string.IsNullOrWhiteSpace(queryParameters.SortBy) ? "-CreatedAt" : queryParameters.SortBy.Trim();
        var isDescending = sortInput.StartsWith('-');
        var sortField = (isDescending ? sortInput[1..] : sortInput).ToLower();

        query = sortField switch
        {
            "fullname" => isDescending
                ? query.OrderByDescending(u => u.FullName)
                : query.OrderBy(u => u.FullName),
            "email" => isDescending
                ? query.OrderByDescending(u => u.Email)
                : query.OrderBy(u => u.Email),
            _ => isDescending
                ? query.OrderByDescending(u => u.CreatedAt)
                : query.OrderBy(u => u.CreatedAt)
        };

        // ---- Paging ----
        var totalCount = await query.CountAsync();

        var items = await query
            .Skip((queryParameters.PageNumber - 1) * queryParameters.PageSize)
            .Take(queryParameters.PageSize)
            .ToListAsync();

        return new PagedResult<UserDto>
        {
            Items = items.Select(MapToDto).ToList(),
            PageNumber = queryParameters.PageNumber,
            PageSize = queryParameters.PageSize,
            TotalCount = totalCount
        };
    }

    public async Task<UserDto?> GetByIdAsync(Guid id)
    {
        var user = await _userRepository.GetByIdAsync(id);
        return user is null ? null : MapToDto(user);
    }

    public async Task<UserDto> CreateAsync(CreateUserRequest request)
    {
        if (request.UniversityId != Guid.Empty && await _universityRepository.GetByIdAsync(request.UniversityId) is null) throw new EntityNotFoundException("University", request.UniversityId);
        var existing = await _userRepository.FindAsync(u => u.Email.ToLower() == request.Email.ToLower());
        if (existing.Any())
            throw new DuplicateEmailException(request.Email);

        var existingCode = await _userRepository.FindAsync(u => u.UserCode == request.UserCode);
        if (existingCode.Any())
            throw new DuplicateUserCodeException(request.UserCode);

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
            Role = request.Role,
            Status = UserStatus.Active
        };

        await _userRepository.AddAsync(user);
        try
        {
            await _userRepository.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            throw new DuplicateEmailException(request.Email);
        }

        return MapToDto(user);
    }

    public async Task<bool> UpdateAsync(Guid id, UpdateUserRequest request)
    {
        var user = await _userRepository.GetByIdAsync(id);
        if (user is null) return false;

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
        if (user is null) return false;

        user.Status = UserStatus.Inactive;
        user.UpdatedAt = DateTimeOffset.UtcNow;

        _userRepository.Update(user);
        await _userRepository.SaveChangesAsync();
        return true;
    }

    private static UserDto MapToDto(AppUser user) => new(
        user.UserId, user.UniversityId, user.UserCode, user.Email, user.FullName, user.Phone,
        user.DateOfBirth, user.Gender, user.Role, user.Status,
        user.CreatedAt, user.UpdatedAt);
}
