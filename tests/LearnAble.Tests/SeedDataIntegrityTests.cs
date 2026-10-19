using LearnAble.BE.Repositories;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public class SeedDataIntegrityTests
{
    private static LearnAbleDbContext CreateInMemoryContext()
    {
        var options = new DbContextOptionsBuilder<LearnAbleDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new LearnAbleDbContext(options);
    }

    [Fact]
    public async Task SeedData_Should_Have_11_Rows_Per_New_Table_With_Valid_Navigation()
    {
        await using var context = CreateInMemoryContext();
        await context.Database.EnsureCreatedAsync();

        Assert.Equal(3, await context.Universities.CountAsync());
        Assert.NotNull(await context.Universities.SingleOrDefaultAsync(u => u.Code == "FPTU"));
        Assert.Equal(11, await context.Departments.CountAsync());
        Assert.Equal(11, await context.Majors.CountAsync());
        Assert.Equal(11, await context.Curriculums.CountAsync());
        Assert.Equal(11, await context.LecturerProfiles.CountAsync());
        Assert.Equal(11, await context.StudentProfiles.CountAsync());
        Assert.Equal(64, await context.Subjects.CountAsync());
        Assert.Equal(30, await context.Topics.CountAsync());
        Assert.Equal(11, await context.Semesters.CountAsync());
        Assert.Equal(30, await context.CourseSections.CountAsync());
        Assert.Equal(30, await context.LearningMaterials.CountAsync());
        Assert.Equal(30, await context.Questions.CountAsync());
        Assert.Equal(30, await context.QuestionOptions.CountAsync());

        Assert.Equal(11, await context.AppUsers.CountAsync(u => u.Role == Repositories.Enums.UserRole.Lecturer));
        Assert.Equal(11, await context.AppUsers.CountAsync(u => u.Role == Repositories.Enums.UserRole.Student));

        var majors = await context.Majors.Include(m => m.Department).ToListAsync();
        Assert.All(majors, m => Assert.NotNull(m.Department));

        Assert.All(await context.Departments.Include(d => d.University).ToListAsync(), d => Assert.NotNull(d.University));
        Assert.All(await context.Subjects.Include(s => s.University).ToListAsync(), s => Assert.NotNull(s.University));
        Assert.All(await context.AppUsers.Include(u => u.University).ToListAsync(), u => Assert.NotNull(u.University));
        Assert.All(await context.Semesters.Include(s => s.University).ToListAsync(), s => Assert.NotNull(s.University));

        var lecturerProfiles = await context.LecturerProfiles.Include(lp => lp.AppUser).Include(lp => lp.Department).ToListAsync();
        Assert.All(lecturerProfiles, lp => Assert.NotNull(lp.AppUser));
        Assert.All(lecturerProfiles, lp => Assert.Equal(Repositories.Enums.UserRole.Lecturer, lp.AppUser.Role));

        var studentProfiles = await context.StudentProfiles
            .Include(sp => sp.AppUser)
            .Include(sp => sp.Major)
            .Include(sp => sp.Curriculum)
            .ToListAsync();
        Assert.All(studentProfiles, sp => Assert.NotNull(sp.AppUser));
        Assert.All(studentProfiles, sp => Assert.NotNull(sp.Major));
        Assert.All(studentProfiles, sp => Assert.NotNull(sp.Curriculum));

        var courseSections = await context.CourseSections.Include(cs => cs.Lecturer).Include(cs => cs.Subject).Include(cs => cs.Semester).ToListAsync();
        Assert.All(courseSections, cs => Assert.NotNull(cs.Lecturer));

        var questions = await context.Questions.Include(q => q.Topic).Include(q => q.CreatedByUser).Include(q => q.Options).ToListAsync();
        Assert.All(questions, q => Assert.NotNull(q.CreatedByUser));
        Assert.Equal(30, questions.Sum(q => q.Options.Count));

        var materials = await context.LearningMaterials.Include(m => m.Topic).Include(m => m.UploadedByUser).ToListAsync();
        Assert.All(materials, m => Assert.NotNull(m.UploadedByUser));

        var topics = await context.Topics
            .Include(t => t.Subject)
            .Include(t => t.LearningMaterials)
            .Include(t => t.Questions)
            .ToListAsync();
        Assert.All(topics, t => Assert.NotNull(t.Subject));
        Assert.All(topics, t => Assert.NotEmpty(t.LearningMaterials));
        Assert.All(topics, t => Assert.NotEmpty(t.Questions));
    }
}
