using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Implementations;
using Microsoft.EntityFrameworkCore;
using Xunit;
using LearnAble.BE.Repositories;
using LearnAble.BE.Services.Exceptions;
namespace LearnAble.BE.Tests;

public class UserServiceTests
{
    private static LearnAbleDbContext CreateInMemoryContext()
    {
        var options = new DbContextOptionsBuilder<LearnAbleDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new LearnAbleDbContext(options);
    }

    private static CreateUserRequest CreateRequest(string suffix, UserRole role = UserRole.Student) =>
        new(
            $"User {suffix}",
            new DateOnly(2000, 1, 1),
            "Other",
            "0900000000",
            $"{suffix}@learnable.edu.vn",
            $"code-{suffix}",
            "password123",
            LearnAble.BE.Services.Mappings.EnumMapping.ToContract(role));

    private static UserService CreateService(LearnAbleDbContext context) =>
        new(new UserRepository(context), new UniversityRepository(context));

    [Fact]
    public async Task CreateAsync_Should_Add_New_User_And_Map_All_Fields()
    {
        await using var context = CreateInMemoryContext();
        var service = CreateService(context);
        var request = CreateRequest(Guid.NewGuid().ToString("N"), UserRole.Lecturer);

        var result = await service.CreateAsync(request);
        var entity = await context.AppUsers.FindAsync(result.UserId);

        Assert.NotNull(entity);
        Assert.Equal(request.FullName, result.FullName);
        Assert.Equal(request.DateOfBirth, result.DateOfBirth);
        Assert.Equal(request.Email, result.Email);
        Assert.Equal(request.UserCode, result.UserCode);
        Assert.Equal(request.Role, result.Role);
        Assert.Equal(LearnAble.BE.Services.Enums.UserStatus.Active, result.Status);
        Assert.NotEqual(request.Password, entity.PasswordHash);
        Assert.True(BCrypt.Net.BCrypt.Verify(request.Password, entity.PasswordHash));
    }

    [Fact]
    public async Task CreateAsync_Should_Throw_When_Email_Already_Exists()
    {
        await using var context = CreateInMemoryContext();
        var service = CreateService(context);
        var firstRequest = CreateRequest(Guid.NewGuid().ToString("N"));
        await service.CreateAsync(firstRequest);

        var duplicateRequest = firstRequest with { FullName = "Another user", UserCode = firstRequest.UserCode + "-2" };

        await Assert.ThrowsAsync<DuplicateEmailException>(() => service.CreateAsync(duplicateRequest));
    }

    [Fact]
    public async Task CreateAsync_Should_Throw_When_UserCode_Already_Exists()
    {
        await using var context = CreateInMemoryContext();
        var service = CreateService(context);
        var firstRequest = CreateRequest(Guid.NewGuid().ToString("N"));
        await service.CreateAsync(firstRequest);

        var duplicateRequest = firstRequest with { Email = "other-" + firstRequest.Email };

        await Assert.ThrowsAsync<DuplicateUserCodeException>(() => service.CreateAsync(duplicateRequest));
    }

    [Fact]
    public async Task GetByIdAsync_Should_Return_User_When_User_Exists()
    {
        await using var context = CreateInMemoryContext();
        var service = CreateService(context);
        var created = await service.CreateAsync(CreateRequest(Guid.NewGuid().ToString("N")));

        var result = await service.GetByIdAsync(created.UserId);

        Assert.NotNull(result);
        Assert.Equal(created.UserId, result.UserId);
        Assert.Equal(created.Email, result.Email);
    }

    [Fact]
    public async Task GetByIdAsync_Should_Return_Null_When_User_Not_Found()
    {
        await using var context = CreateInMemoryContext();
        var service = CreateService(context);

        var result = await service.GetByIdAsync(Guid.NewGuid());

        Assert.Null(result);
    }

    [Fact]
    public async Task UpdateAsync_Should_Update_User_Fields()
    {
        await using var context = CreateInMemoryContext();
        var service = CreateService(context);
        var created = await service.CreateAsync(CreateRequest(Guid.NewGuid().ToString("N")));
        var request = new UpdateUserRequest("Updated name", new DateOnly(1999, 2, 2), "Female", "0911111111");

        var result = await service.UpdateAsync(created.UserId, request);
        var updated = await service.GetByIdAsync(created.UserId);

        Assert.True(result);
        Assert.NotNull(updated);
        Assert.Equal(request.FullName, updated.FullName);
        Assert.Equal(request.DateOfBirth, updated.DateOfBirth);
        Assert.Equal(request.Gender, updated.Gender);
        Assert.Equal(request.Phone, updated.Phone);
        Assert.True(updated.UpdatedAt > created.UpdatedAt);
    }

    [Fact]
    public async Task UpdateAsync_Should_Return_False_When_User_Not_Found()
    {
        await using var context = CreateInMemoryContext();
        var service = CreateService(context);

        var result = await service.UpdateAsync(Guid.NewGuid(), new UpdateUserRequest("Name", new DateOnly(2000, 1, 1), "Other", "0900000000"));

        Assert.False(result);
    }

    [Fact]
    public async Task DeactivateAsync_Should_Set_Status_To_Inactive()
    {
        await using var context = CreateInMemoryContext();
        var service = CreateService(context);
        var created = await service.CreateAsync(CreateRequest(Guid.NewGuid().ToString("N")));

        var result = await service.DeactivateAsync(created.UserId);
        var deactivated = await service.GetByIdAsync(created.UserId);

        Assert.True(result);
        Assert.NotNull(deactivated);
        Assert.Equal(LearnAble.BE.Services.Enums.UserStatus.Inactive, deactivated.Status);
        Assert.True(deactivated.UpdatedAt > created.UpdatedAt);
    }

    [Fact]
    public async Task DeactivateAsync_Should_Return_False_When_User_Not_Found()
    {
        await using var context = CreateInMemoryContext();
        var service = CreateService(context);

        var result = await service.DeactivateAsync(Guid.NewGuid());

        Assert.False(result);
    }

    [Fact]
    public async Task GetAllAsync_Should_Search_Filter_And_Page_Users()
    {
        await using var context = CreateInMemoryContext();
        var service = CreateService(context);
        var suffix = Guid.NewGuid().ToString("N");
        await service.CreateAsync(CreateRequest($"alpha-{suffix}", UserRole.Lecturer));
        await service.CreateAsync(CreateRequest($"beta-{suffix}", UserRole.Student));

        var result = await service.GetAllAsync(new UserQueryParameters
        {
            SearchTerm = suffix,
            Role = LearnAble.BE.Services.Enums.UserRole.Lecturer,
            PageNumber = 1,
            PageSize = 1
        });

        Assert.Equal(1, result.TotalCount);
        Assert.Single(result.Items);
        Assert.Contains($"alpha-{suffix}", result.Items[0].Email);
        Assert.Equal(1, result.PageNumber);
        Assert.Equal(1, result.PageSize);
    }
}
