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
    private readonly IGenericRepository<User> _userRepository;

    public UserService(IGenericRepository<User> userRepository)
    {
        _userRepository = userRepository;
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

        // ---- Sort: prefix "-" for sorting----
        var sortInput = string.IsNullOrWhiteSpace(queryParameters.SortBy) ? "-CreatedAt" : queryParameters.SortBy.Trim();
        var isDescending = sortInput.StartsWith('-');
        var sortField = (isDescending ? sortInput[1..] : sortInput).ToLower();

        query = sortField switch
        {
            "FullName" => isDescending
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
        var existing = await _userRepository.FindAsync(u => u.Email.ToLower() == request.Email.ToLower());
        if (existing.Any())
            throw new DuplicateEmailException(request.Email);

        if (!string.IsNullOrWhiteSpace(request.UserName))
        {
            var existingCode = await _userRepository.FindAsync(u => u.UserName == request.UserName);
            if (existingCode.Any())
                throw new DuplicateUserNameException(request.UserName);
        }

        var user = new User
        {
            FullName = request.FullName,
            Dob = request.Dob,
            Gender = request.Gender,
            PhoneNumber = request.PhoneNumber,
            Address = request.Address,
            Email = request.Email,
            UserCode = request.UserCode,
            UserName = request.UserName,
            HashPassword = BCrypt.Net.BCrypt.HashPassword(request.Password),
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
        user.Dob = request.Dob;
        user.Gender = request.Gender;
        user.PhoneNumber = request.PhoneNumber;
        user.Address = request.Address;
        user.UpdatedAt = DateTime.UtcNow;

        _userRepository.Update(user);
        await _userRepository.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeactivateAsync(Guid id)
    {
        var user = await _userRepository.GetByIdAsync(id);
        if (user is null) return false;

        user.Status = UserStatus.Inactive;
        user.UpdatedAt = DateTime.UtcNow;

        _userRepository.Update(user);
        await _userRepository.SaveChangesAsync();
        return true;
    }

    private static UserDto MapToDto(User user) => new(
    user.UserId, user.FullName, user.Dob, user.Gender, user.PhoneNumber,
    user.Address, user.Email,user.UserCode, user.UserName, user.Role, user.Status,
    user.CreatedAt, user.UpdatedAt);
}
