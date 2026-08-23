//using LearnAble.BE.Services.DTOs;
//using LearnAble.BE.Services.Implementations;
//using LearnAble.BE.Repositories.Entities;
//using LearnAble.BE.Repositories.Implementations;
//using Microsoft.EntityFrameworkCore;
//using Xunit;
//using LearnAble.BE.Repositories;
//using LearnAble.BE.Services;
//namespace LearnAble.BE.Tests;

//public class UserServiceTests
//{
//    private static LearnAbleDbContext CreateInMemoryContext()
//    {
//        var options = new DbContextOptionsBuilder<LearnAbleDbContext>()
//            .UseInMemoryDatabase(Guid.NewGuid().ToString())
//            .Options;
//        return new LearnAbleDbContext(options);
//    }

//    [Fact]
//    public async Task CreateAsync_Should_Add_New_User_And_Return_Dto()
//    {
//        // Arrange
//        await using var context = CreateInMemoryContext();
//        var repository = new GenericRepository<User>(context);
//        var service = new UserService(repository);

//        var request = new CreateUserRequest("Nguyen Van A", "a@learnable.edu.vn", "password123", true);

//        // Act
//        var result = await service.CreateAsync(request);

//        // Assert
//        Assert.NotEqual(Guid.Empty, result.Id);
//        Assert.Equal(request.FullName, result.FullName);
//        Assert.Equal(request.Email, result.Email);
//        Assert.True(result.IsDisabilitySupportEnabled);
//    }

//    [Fact]
//    public async Task GetByIdAsync_Should_Return_Null_When_User_Not_Found()
//    {
//        // Arrange
//        await using var context = CreateInMemoryContext();
//        var repository = new GenericRepository<User>(context);
//        var service = new UserService(repository);

//        // Act
//        var result = await service.GetByIdAsync(Guid.NewGuid());

//        // Assert
//        Assert.Null(result);
//    }

//    [Fact]
//    public async Task DeleteAsync_Should_SoftDelete_User()
//    {
//        // Arrange
//        await using var context = CreateInMemoryContext();
//        var repository = new GenericRepository<User>(context);
//        var service = new UserService(repository);
//        var created = await service.CreateAsync(new CreateUserRequest("Tran Thi B", "b@learnable.edu.vn", "password123", false));

//        // Act
//        var deleted = await service.DeleteAsync(created.Id);
//        var afterDelete = await service.GetByIdAsync(created.Id);

//        // Assert
//        Assert.True(deleted);
//        Assert.Null(afterDelete); // do query filter IsDeleted
//    }
//}
