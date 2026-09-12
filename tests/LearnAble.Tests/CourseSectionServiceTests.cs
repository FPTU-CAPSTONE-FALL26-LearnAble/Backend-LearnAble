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

public class CourseSectionServiceTests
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

    private static CourseSectionService CreateService(LearnAbleDbContext context) =>
        new(new GenericRepository<CourseSection>(context),
            new GenericRepository<Subject>(context),
            new GenericRepository<Semester>(context),
            new GenericRepository<AppUser>(context));

    [Fact]
    public async Task CreateAsync_Should_Add_Section_As_Open()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var subject = await context.Subjects.FirstAsync();
        var semester = await context.Semesters.FirstAsync();
        var lecturer = await context.AppUsers.FirstAsync(u => u.Role == UserRole.Lecturer);

        var result = await service.CreateAsync(
            new CreateCourseSectionRequest(subject.SubjectId, semester.SemesterId, lecturer.UserId, "ZZ-99", 40));

        Assert.Equal(CourseSectionStatus.Open, result.Status);
        Assert.Equal(lecturer.UserId, result.LecturerId);
        Assert.Equal(UserRole.Lecturer, result.LecturerRole);
        Assert.Equal((short)40, result.Capacity);
    }

    [Fact]
    public async Task CreateAsync_Should_Allow_A_Section_Without_A_Lecturer()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var subject = await context.Subjects.FirstAsync();
        var semester = await context.Semesters.FirstAsync();

        var result = await service.CreateAsync(
            new CreateCourseSectionRequest(subject.SubjectId, semester.SemesterId, null, "ZZ-98", null));

        Assert.Null(result.LecturerId);
    }

    [Fact]
    public async Task CreateAsync_Should_Throw_When_Assigned_User_Is_Not_A_Lecturer()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var subject = await context.Subjects.FirstAsync();
        var semester = await context.Semesters.FirstAsync();
        var student = await context.AppUsers.FirstAsync(u => u.Role == UserRole.Student);

        // The composite FK only resolves for a real lecturer.
        var request = new CreateCourseSectionRequest(
            subject.SubjectId, semester.SemesterId, student.UserId, "ZZ-97", 30);

        await Assert.ThrowsAsync<InvalidRequestException>(() => service.CreateAsync(request));
    }

    [Fact]
    public async Task CreateAsync_Should_Throw_When_Subject_Or_Semester_Missing()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var subject = await context.Subjects.FirstAsync();
        var semester = await context.Semesters.FirstAsync();

        await Assert.ThrowsAsync<EntityNotFoundException>(() => service.CreateAsync(
            new CreateCourseSectionRequest(Guid.NewGuid(), semester.SemesterId, null, "ZZ-96", null)));

        await Assert.ThrowsAsync<EntityNotFoundException>(() => service.CreateAsync(
            new CreateCourseSectionRequest(subject.SubjectId, Guid.NewGuid(), null, "ZZ-95", null)));
    }

    [Fact]
    public async Task CreateAsync_Should_Throw_When_SectionCode_Repeats_Within_A_Semester()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var seeded = await context.CourseSections.FirstAsync();
        var subject = await context.Subjects.FirstAsync();

        var request = new CreateCourseSectionRequest(
            subject.SubjectId, seeded.SemesterId, null, seeded.SectionCode, null);

        await Assert.ThrowsAsync<DuplicateCodeException>(() => service.CreateAsync(request));
    }

    [Fact]
    public async Task CreateAsync_Should_Allow_The_Same_Code_In_A_Different_Semester()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var seeded = await context.CourseSections.FirstAsync();
        var subject = await context.Subjects.FirstAsync();

        var codesInUse = await context.CourseSections
            .Where(cs => cs.SectionCode == seeded.SectionCode)
            .Select(cs => cs.SemesterId)
            .ToListAsync();
        var otherSemester = await context.Semesters.FirstAsync(s => !codesInUse.Contains(s.SemesterId));

        // Unique is (semester_id, section_code), not the code alone.
        var result = await service.CreateAsync(new CreateCourseSectionRequest(
            subject.SubjectId, otherSemester.SemesterId, null, seeded.SectionCode, null));

        Assert.Equal(seeded.SectionCode, result.SectionCode);
        Assert.Equal(otherSemester.SemesterId, result.SemesterId);
    }

    [Fact]
    public async Task UpdateAsync_Should_Reassign_The_Lecturer()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var subject = await context.Subjects.FirstAsync();
        var semester = await context.Semesters.FirstAsync();
        var lecturers = await context.AppUsers.Where(u => u.Role == UserRole.Lecturer).Take(2).ToListAsync();
        var created = await service.CreateAsync(new CreateCourseSectionRequest(
            subject.SubjectId, semester.SemesterId, lecturers[0].UserId, "ZZ-94", 30));

        var updated = await service.UpdateAsync(created.SectionId,
            new UpdateCourseSectionRequest(lecturers[1].UserId, 45));
        var reloaded = await service.GetByIdAsync(created.SectionId);

        Assert.True(updated);
        Assert.NotNull(reloaded);
        Assert.Equal(lecturers[1].UserId, reloaded.LecturerId);
        Assert.Equal((short)45, reloaded.Capacity);
    }

    [Fact]
    public async Task UpdateAsync_Should_Return_False_When_Not_Found()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);

        Assert.False(await service.UpdateAsync(Guid.NewGuid(), new UpdateCourseSectionRequest(null, 10)));
    }

    [Fact]
    public async Task Close_Cancel_And_Open_Should_Move_Through_The_Lifecycle()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var seeded = await context.CourseSections.FirstAsync();

        Assert.True(await service.CloseAsync(seeded.SectionId));
        Assert.Equal(CourseSectionStatus.Closed, (await service.GetByIdAsync(seeded.SectionId))!.Status);

        Assert.True(await service.CancelAsync(seeded.SectionId));
        Assert.Equal(CourseSectionStatus.Cancelled, (await service.GetByIdAsync(seeded.SectionId))!.Status);

        Assert.True(await service.OpenAsync(seeded.SectionId));
        Assert.Equal(CourseSectionStatus.Open, (await service.GetByIdAsync(seeded.SectionId))!.Status);
    }

    [Fact]
    public async Task GetAllAsync_Should_Filter_By_Semester_And_Lecturer()
    {
        await using var context = await CreateInMemoryContextAsync();
        var service = CreateService(context);
        var seeded = await context.CourseSections.FirstAsync();

        var bySemester = await service.GetAllAsync(new CourseSectionQueryParameters
        {
            SemesterId = seeded.SemesterId,
            PageSize = 100
        });
        var byLecturer = await service.GetAllAsync(new CourseSectionQueryParameters
        {
            LecturerId = seeded.LecturerId,
            PageSize = 100
        });

        Assert.All(bySemester.Items, cs => Assert.Equal(seeded.SemesterId, cs.SemesterId));
        Assert.All(byLecturer.Items, cs => Assert.Equal(seeded.LecturerId, cs.LecturerId));
    }
}
