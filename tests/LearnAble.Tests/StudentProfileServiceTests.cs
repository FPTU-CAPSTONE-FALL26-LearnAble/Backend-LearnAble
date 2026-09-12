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
        new(new GenericRepository<StudentProfile>(context),
            new GenericRepository<AppUser>(context),
            new GenericRepository<Major>(context),
            new GenericRepository<Specialization>(context),
            new GenericRepository<Curriculum>(context));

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
        return new CreateStudentProfileRequest(userId, major.MajorId, null, curriculum.CurriculumId, 2025, 1);
    }

    [Fact]
    public async Task CreateAsync_Should_Attach_Profile_As_Studying()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var student = await AddFreeUserAsync(context, UserRole.Student);

        var result = await service.CreateAsync(await BuildRequestAsync(context, student.UserId));

        Assert.Equal(student.UserId, result.UserId);
        Assert.Equal(UserRole.Student, result.UserRole);
        Assert.Equal(EnrollmentStatus.Studying, result.EnrollmentStatus);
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
            new CreateStudentProfileRequest(student.UserId, Guid.NewGuid(), null, curriculum.CurriculumId, 2025, 1)));

        await Assert.ThrowsAsync<EntityNotFoundException>(() => service.CreateAsync(
            new CreateStudentProfileRequest(student.UserId, major.MajorId, null, Guid.NewGuid(), 2025, 1)));
    }

    [Fact]
    public async Task CreateAsync_Should_Throw_When_Specialization_Does_Not_Exist()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var student = await AddFreeUserAsync(context, UserRole.Student);
        var major = await context.Majors.FirstAsync();
        var curriculum = await context.Curriculums.FirstAsync();

        var request = new CreateStudentProfileRequest(
            student.UserId, major.MajorId, Guid.NewGuid(), curriculum.CurriculumId, 2025, 1);

        await Assert.ThrowsAsync<EntityNotFoundException>(() => service.CreateAsync(request));
    }

    [Fact]
    public async Task UpdateAsync_Should_Change_Specialization_And_Semester_Only()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var seeded = await context.StudentProfiles.FirstAsync();
        var specialization = await context.Specializations.FirstAsync();

        var updated = await service.UpdateAsync(seeded.StudentProfileId,
            new UpdateStudentProfileRequest(specialization.SpecializationId, 7));
        var reloaded = await service.GetByIdAsync(seeded.StudentProfileId);

        Assert.True(updated);
        Assert.NotNull(reloaded);
        Assert.Equal(specialization.SpecializationId, reloaded.SpecializationId);
        Assert.Equal((short)7, reloaded.CurrentSemester);
        Assert.Equal(seeded.MajorId, reloaded.MajorId);            // untouched
        Assert.Equal(seeded.IntakeYear, reloaded.IntakeYear);      // untouched
    }

    [Fact]
    public async Task UpdateAsync_Should_Return_False_When_Not_Found()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);

        Assert.False(await service.UpdateAsync(Guid.NewGuid(), new UpdateStudentProfileRequest(null, 1)));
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

        Assert.True(await service.ChangeEnrollmentStatusAsync(seeded.StudentProfileId, status));
        Assert.Equal(status, (await service.GetByIdAsync(seeded.StudentProfileId))!.EnrollmentStatus);
    }

    [Fact]
    public async Task ChangeEnrollmentStatusAsync_Should_Return_False_When_Not_Found()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);

        Assert.False(await service.ChangeEnrollmentStatusAsync(Guid.NewGuid(), EnrollmentStatus.Graduated));
    }

    [Fact]
    public async Task DeleteAsync_Should_Remove_The_Profile_But_Keep_The_User()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var seeded = await context.StudentProfiles.FirstAsync();
        var userId = seeded.UserId;

        Assert.True(await service.DeleteAsync(seeded.StudentProfileId));
        Assert.Null(await service.GetByIdAsync(seeded.StudentProfileId));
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
            EnrollmentStatus = EnrollmentStatus.Graduated,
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
