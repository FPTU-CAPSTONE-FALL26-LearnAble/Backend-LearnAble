using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Implementations;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public class StudentProfileServiceTests
{
    // EnsureCreated is what makes the InMemory provider apply HasData seed rows.
    private static async Task<LearnAbleDbContext> CreateInMemoryContextAsync()
    {
        var options = new DbContextOptionsBuilder<LearnAbleDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var context = new LearnAbleDbContext(options);
        await context.Database.EnsureCreatedAsync();
        return context;
    }

    private static StudentProfileService CreateService(LearnAbleDbContext context) =>
        new(new StudentProfileRepository(context),
            new UserRepository(context),
            new MajorRepository(context),
            new CurriculumRepository(context));

    /// <summary>
    /// Every seeded student already owns a profile and user_id is UNIQUE,
    /// so a happy-path create needs a brand new user.
    /// </summary>
    private static async Task<AppUser> AddFreeUserAsync(LearnAbleDbContext context, UserRole role)
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var user = new AppUser
        {
            UserCode = $"TMP{suffix}",
            Email = $"{suffix}@learnable.edu.vn",
            PasswordHash = "hash",
            FullName = "Temp User",
            Role = role
        };
        context.AppUsers.Add(user);
        await context.SaveChangesAsync();
        return user;
    }

    private static async Task<CreateStudentProfileRequest> BuildRequestAsync(LearnAbleDbContext context, Guid userId)
    {
        var major = await context.Majors.FirstAsync();
        var curriculum = await context.Curriculums.FirstAsync();
        return new CreateStudentProfileRequest(userId, major.MajorId, curriculum.CurriculumId, 2025, 1);
    }

    [Fact]
    public async Task CreateAsync_Should_Attach_Profile_As_Studying()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var student = await AddFreeUserAsync(context, UserRole.Student);

        var result = await service.CreateAsync(await BuildRequestAsync(context, student.UserId));

        Assert.Equal(student.UserId, result.UserId);
        Assert.Equal(LearnAble.BE.Services.Enums.UserRole.Student, result.UserRole);
        Assert.Equal(LearnAble.BE.Services.Enums.EnrollmentStatus.Studying, result.EnrollmentStatus);
        Assert.Equal((short)2025, result.IntakeYear);
    }

    [Fact]
    public async Task CreateAsync_Should_Throw_When_User_Is_Not_A_Student()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var admin = await context.AppUsers.FirstAsync(u => u.Role == UserRole.Admin);
        var request = await BuildRequestAsync(context, admin.UserId);

        await Assert.ThrowsAsync<InvalidRequestException>(() => service.CreateAsync(request));
    }

    [Fact]
    public async Task CreateAsync_Should_Throw_When_The_Student_Already_Has_A_Profile()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var seeded = await context.StudentProfiles.FirstAsync();
        var request = await BuildRequestAsync(context, seeded.UserId);

        await Assert.ThrowsAsync<DuplicateProfileException>(() => service.CreateAsync(request));
    }

    [Fact]
    public async Task CreateAsync_Should_Throw_When_Major_Or_Curriculum_Missing()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var student = await AddFreeUserAsync(context, UserRole.Student);
        var curriculum = await context.Curriculums.FirstAsync();
        var major = await context.Majors.FirstAsync();

        await Assert.ThrowsAsync<EntityNotFoundException>(() => service.CreateAsync(
            new CreateStudentProfileRequest(student.UserId, Guid.NewGuid(), curriculum.CurriculumId, 2025, 1)));

        await Assert.ThrowsAsync<EntityNotFoundException>(() => service.CreateAsync(
            new CreateStudentProfileRequest(student.UserId, major.MajorId, Guid.NewGuid(), 2025, 1)));
    }

    [Fact]
    public async Task UpdateAsync_Should_Change_Semester_Only()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var seeded = await context.StudentProfiles.FirstAsync();
        var updated = await service.UpdateAsync(seeded.UserId, new UpdateStudentProfileRequest(7));
        var reloaded = await service.GetByIdAsync(seeded.UserId);

        Assert.True(updated);
        Assert.NotNull(reloaded);
        Assert.Equal((short)7, reloaded.CurrentSemester);
        Assert.Equal(seeded.MajorId, reloaded.MajorId);            // untouched
        Assert.Equal(seeded.IntakeYear, reloaded.IntakeYear);      // untouched
    }

    [Fact]
    public async Task UpdateAsync_Should_Return_False_When_Not_Found()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);

        Assert.False(await service.UpdateAsync(Guid.NewGuid(), new UpdateStudentProfileRequest(1)));
    }

    [Theory]
    [InlineData(EnrollmentStatus.Reserved)]
    [InlineData(EnrollmentStatus.Graduated)]
    [InlineData(EnrollmentStatus.DroppedOut)]
    [InlineData(EnrollmentStatus.Studying)]
    public async Task ChangeEnrollmentStatusAsync_Should_Set_Any_Status(EnrollmentStatus status)
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var seeded = await context.StudentProfiles.FirstAsync();

        Assert.True(await service.ChangeEnrollmentStatusAsync(seeded.UserId, LearnAble.BE.Services.Mappings.EnumMapping.ToContract(status)));
        Assert.Equal(LearnAble.BE.Services.Mappings.EnumMapping.ToContract(status), (await service.GetByIdAsync(seeded.UserId))!.EnrollmentStatus);
    }

    [Fact]
    public async Task ChangeEnrollmentStatusAsync_Should_Return_False_When_Not_Found()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);

        Assert.False(await service.ChangeEnrollmentStatusAsync(Guid.NewGuid(), LearnAble.BE.Services.Enums.EnrollmentStatus.Graduated));
    }

    [Fact]
    public async Task DeleteAsync_Should_Remove_The_Profile_But_Keep_The_User()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var seeded = await context.StudentProfiles.FirstAsync();
        var userId = seeded.UserId;

        Assert.True(await service.DeleteAsync(seeded.UserId));
        Assert.Null(await service.GetByIdAsync(seeded.UserId));
        Assert.NotNull(await context.AppUsers.FindAsync(userId));
    }

    [Fact]
    public async Task GetAllAsync_Should_Filter_By_Status_And_Major()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var seeded = await context.StudentProfiles.FirstAsync();

        var graduated = await service.GetAllAsync(new StudentProfileQueryParameters
        {
            EnrollmentStatus = LearnAble.BE.Services.Enums.EnrollmentStatus.Graduated,
            PageSize = 100
        });
        var byMajor = await service.GetAllAsync(new StudentProfileQueryParameters
        {
            MajorId = seeded.MajorId,
            PageSize = 100
        });

        // The seed has exactly two graduated students.
        Assert.Equal(2, graduated.TotalCount);
        Assert.All(byMajor.Items, sp => Assert.Equal(seeded.MajorId, sp.MajorId));
    }
}
