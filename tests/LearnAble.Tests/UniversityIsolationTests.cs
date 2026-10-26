using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Repositories.Tenancy;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Xunit;

namespace LearnAble.BE.Tests;

public class UniversityIsolationTests
{
    private sealed record Scope(Guid? UniversityId, bool IsSuperAdmin = false) : IUniversityContext;
    private sealed class School
    {
        public University University { get; } = new();
        public AppUser User { get; } = new() { Role = UserRole.Lecturer };
        public AppUser StudentUser { get; } = new() { Role = UserRole.Student };
        public Department Department { get; } = new();
        public Subject Subject { get; } = new();
        public Semester Semester { get; } = new();
        public Major Major { get; } = new();
        public Curriculum Curriculum { get; } = new();
        public Topic Topic { get; } = new();
        public Question Question { get; } = new();
        public QuestionOption Option { get; } = new();
        public LearningMaterial Material { get; } = new();
        public StudentProfile Student { get; } = new();
        public LecturerProfile Lecturer { get; } = new();
        public RefreshToken Refresh { get; } = new();
        public QuestionAudio QuestionAudio { get; } = new() { Bucket = "test", ObjectKey = "question.mp3", OriginalFileName = "question.mp3" };
        public QuestionOptionAudio OptionAudio { get; } = new() { Bucket = "test", ObjectKey = "option.mp3", OriginalFileName = "option.mp3" };
        public School(string suffix)
        {
            University.Code = University.Subdomain = University.EmailDomain = suffix;
            User.UniversityId = Department.UniversityId = Subject.UniversityId = Semester.UniversityId = University.UniversityId;
            User.Email = suffix + "@example.com"; User.UserCode = suffix;
            StudentUser.UniversityId = University.UniversityId; StudentUser.Email = suffix + "student@example.com"; StudentUser.UserCode = suffix + "student";
            Department.DepartmentCode = Subject.SubjectCode = Semester.SemesterCode = Major.MajorCode = Curriculum.CurriculumCode = suffix;
            Subject.DepartmentId = Department.DepartmentId;
            Major.DepartmentId = Department.DepartmentId;
            Curriculum.MajorId = Major.MajorId;
            Topic.SubjectId = Subject.SubjectId;
            Question.TopicId = Material.TopicId = Topic.TopicId;
            Question.CreatedBy = Material.UploadedBy = User.UserId;
            Option.QuestionId = Question.QuestionId;
            QuestionAudio.QuestionId = Question.QuestionId; OptionAudio.OptionId = Option.OptionId;
            Student.UserId = StudentUser.UserId; Lecturer.UserId = Refresh.UserId = User.UserId;
            Student.MajorId = Major.MajorId; Student.CurriculumId = Curriculum.CurriculumId;
            Lecturer.DepartmentId = Department.DepartmentId;
        }
        public object[] Entities => [University, User, StudentUser, Department, Subject, Semester, Major, Curriculum, Topic,
            Question, Option, Material, Student, Lecturer, Refresh, QuestionAudio, OptionAudio];
    }

    private static async Task<(DbContextOptions<LearnAbleDbContext> Options, School A, School B)> FixtureAsync()
    {
        var options = new DbContextOptionsBuilder<LearnAbleDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        var a = new School("A"); var b = new School("B");
        await using var db = new LearnAbleDbContext(options);
        db.AddRange(a.Entities); db.AddRange(b.Entities); await db.SaveChangesAsync();
        return (options, a, b);
    }

    private static IQueryable<Guid> Ids(LearnAbleDbContext db, string entity) => entity switch
    {
        "University" => db.Universities.Select(e => e.UniversityId),
        "User" => db.AppUsers.Where(e => e.Role == UserRole.Lecturer).Select(e => e.UserId),
        "Department" => db.Departments.Select(e => e.DepartmentId),
        "Subject" => db.Subjects.Select(e => e.SubjectId),
        "Semester" => db.Semesters.Select(e => e.SemesterId),
        "Major" => db.Majors.Select(e => e.MajorId),
        "Curriculum" => db.Curriculums.Select(e => e.CurriculumId),
        "Topic" => db.Topics.Select(e => e.TopicId),
        "Question" => db.Questions.Select(e => e.QuestionId),
        "Option" => db.QuestionOptions.Select(e => e.OptionId),
        "Material" => db.LearningMaterials.Select(e => e.MaterialId),
        "Student" => db.StudentProfiles.Select(e => e.UserId),
        "Lecturer" => db.LecturerProfiles.Select(e => e.UserId),
        "Refresh" => db.RefreshTokens.Select(e => e.Id),
        "QuestionAudio" => db.QuestionAudios.Select(e => e.AudioId),
        "OptionAudio" => db.QuestionOptionAudios.Select(e => e.AudioId),
        _ => throw new ArgumentException(entity)
    };

    [Theory]
    [InlineData("University")]
    [InlineData("User")]
    [InlineData("Department")]
    [InlineData("Subject")]
    [InlineData("Semester")]
    [InlineData("Major")]
    [InlineData("Curriculum")]
    [InlineData("Topic")]
    [InlineData("Question")]
    [InlineData("Option")]
    [InlineData("Material")]
    [InlineData("Student")]
    [InlineData("Lecturer")]
    [InlineData("Refresh")]
    [InlineData("QuestionAudio")]
    [InlineData("OptionAudio")]
    public async Task Queries_Respect_Each_Request_Scope_And_Fail_Closed(string entity)
    {
        var (options, a, b) = await FixtureAsync();
        await using var own = new LearnAbleDbContext(options, new Scope(a.University.UniversityId));
        await using var other = new LearnAbleDbContext(options, new Scope(b.University.UniversityId));
        await using var anonymous = new LearnAbleDbContext(options, new Scope(null));
        await using var admin = new LearnAbleDbContext(options, new Scope(a.University.UniversityId, true));
        var first = Assert.Single(await Ids(own, entity).ToListAsync());
        var second = Assert.Single(await Ids(other, entity).ToListAsync());
        Assert.NotEqual(first, second);
        Assert.Empty(await Ids(anonymous, entity).ToListAsync());
        Assert.Equal(2, await Ids(admin, entity).CountAsync());
    }

    [Fact]
    public async Task Repository_Does_Not_Expose_Tracked_Foreign_Entities_By_Id()
    {
        var (options, a, b) = await FixtureAsync();
        await using var db = new LearnAbleDbContext(options, new Scope(a.University.UniversityId));
        await db.Departments.IgnoreQueryFilters().SingleAsync(d => d.DepartmentId == b.Department.DepartmentId);
        var repository = new DepartmentRepository(db);
        Assert.Null(await repository.GetByIdAsync(b.Department.DepartmentId));
        Assert.NotNull(await repository.GetByIdAsync(a.Department.DepartmentId));
    }

    [Fact]
    public async Task Service_Pagination_And_Explicit_Foreign_Filter_Remain_Scoped()
    {
        var (options, a, b) = await FixtureAsync();
        await using var db = new LearnAbleDbContext(options, new Scope(a.University.UniversityId));
        var service = new DepartmentService(new DepartmentRepository(db), new UniversityRepository(db));
        var page = await service.GetAllAsync(new DepartmentQueryParameters());
        Assert.Equal(1, page.TotalCount); Assert.Single(page.Items);
        var foreign = await service.GetAllAsync(new DepartmentQueryParameters { UniversityId = b.University.UniversityId });
        Assert.Equal(0, foreign.TotalCount); Assert.Empty(foreign.Items);
        Assert.Null(await service.GetByIdAsync(b.Department.DepartmentId));
        Assert.False(await service.DeactivateAsync(b.Department.DepartmentId));
    }

    [Fact]
    public async Task Creates_Assign_Current_University_And_Reject_Forged_University()
    {
        var (options, a, b) = await FixtureAsync();
        await using (var db = new LearnAbleDbContext(options, new Scope(a.University.UniversityId)))
        {
            var entity = new Department { DepartmentCode = "NEW" };
            db.Add(entity); await db.SaveChangesAsync(); Assert.Equal(a.University.UniversityId, entity.UniversityId);
        }
        await using var forged = new LearnAbleDbContext(options, new Scope(a.University.UniversityId));
        forged.Add(new Department { UniversityId = b.University.UniversityId });
        await Assert.ThrowsAsync<UniversityAccessException>(() => forged.SaveChangesAsync());
    }

    [Theory]
    [InlineData("Student")]
    [InlineData("Lecturer")]
    [InlineData("Question")]
    [InlineData("Material")]
    [InlineData("Subject")]
    [InlineData("Curriculum")]
    [InlineData("Option")]
    [InlineData("QuestionAudio")]
    [InlineData("OptionAudio")]
    public async Task Creates_Reject_Cross_University_Relationships(string entity)
    {
        var (options, a, b) = await FixtureAsync();
        await using var db = new LearnAbleDbContext(options, new Scope(a.University.UniversityId));
        object invalid = entity switch
        {
            "Student" => new StudentProfile { UserId = a.User.UserId, MajorId = a.Major.MajorId, CurriculumId = b.Curriculum.CurriculumId },
            "Lecturer" => new LecturerProfile { UserId = a.User.UserId, DepartmentId = b.Department.DepartmentId },
            "Question" => new Question { TopicId = a.Topic.TopicId, CreatedBy = b.User.UserId ,ExamTypeId = LearnAble.BE.Repositories.Seed.ExamTypeSeedData.DevelopmentFinalId},
            "Material" => new LearningMaterial { TopicId = a.Topic.TopicId, UploadedBy = b.User.UserId },
            "Subject" => new Subject { DepartmentId = b.Department.DepartmentId },
            "Curriculum" => new Curriculum { MajorId = a.Major.MajorId, ApprovedBy = b.User.UserId },
            "Option" => new QuestionOption { QuestionId = b.Question.QuestionId },
            "QuestionAudio" => new QuestionAudio { QuestionId = b.Question.QuestionId },
            "OptionAudio" => new QuestionOptionAudio { OptionId = b.Option.OptionId },
            _ => throw new ArgumentException(entity)
        };
        db.Add(invalid);
        await Assert.ThrowsAsync<UniversityAccessException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Valid_Relationships_Are_Saved_And_Updates_Cannot_Move_To_Other_University()
    {
        var (options, a, b) = await FixtureAsync();
        await using var db = new LearnAbleDbContext(options, new Scope(a.University.UniversityId));
        var subject = new Subject { UniversityId = a.University.UniversityId, DepartmentId = a.Department.DepartmentId };
        db.Add(subject); await db.SaveChangesAsync();
        subject.DepartmentId = b.Department.DepartmentId;
        await Assert.ThrowsAsync<UniversityAccessException>(() => db.SaveChangesAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Foreign_Tracked_Updates_And_Deletes_Are_Blocked(bool delete)
    {
        var (options, a, b) = await FixtureAsync();
        await using var db = new LearnAbleDbContext(options, new Scope(a.University.UniversityId));
        var foreign = await db.Departments.IgnoreQueryFilters().SingleAsync(d => d.DepartmentId == b.Department.DepartmentId);
        if (delete) db.Remove(foreign); else foreign.DepartmentName = "attack";
        await Assert.ThrowsAsync<UniversityAccessException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Admin_Cannot_Manage_Universities_Or_Create_SuperAdmin()
    {
        var (options, a, _) = await FixtureAsync();
        await using (var db = new LearnAbleDbContext(options, new Scope(a.University.UniversityId)))
        {
            db.Add(new University());
            await Assert.ThrowsAsync<UniversityAccessException>(() => db.SaveChangesAsync());
        }
        await using var users = new LearnAbleDbContext(options, new Scope(a.University.UniversityId));
        users.Add(new AppUser { UniversityId = a.University.UniversityId, Role = UserRole.Admin, IsSuperAdmin = true });
        await Assert.ThrowsAsync<UniversityAccessException>(() => users.SaveChangesAsync());
    }

    [Fact]
    public async Task SuperAdmin_Can_Manage_Universities_But_Cannot_Link_Two_Schools()
    {
        var (options, a, b) = await FixtureAsync();
        await using var db = new LearnAbleDbContext(options, new Scope(a.University.UniversityId, true));
        db.Add(new University { Code = "C" }); await db.SaveChangesAsync();
        db.Add(new Subject { UniversityId = a.University.UniversityId, DepartmentId = b.Department.DepartmentId });
        await Assert.ThrowsAsync<UniversityAccessException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public void Jwt_Contains_University_And_User_Role()
    {
        var id = Guid.NewGuid();
        var service = new JwtService(Options.Create(new JwtSettings { Secret = new string('x', 64), Issuer = "test", Audience = "test" }));
        var token = new JwtSecurityTokenHandler().ReadJwtToken(service.GenerateAccessToken(Guid.NewGuid(), "User", "a@example.com", "Admin", id, false));
        Assert.Contains(token.Claims, c => c.Type == "university_id" && c.Value == id.ToString());
        Assert.Contains(token.Claims, c => c.Value == "Admin");
    }

    [Fact]
    public async Task SuperAdmin_Cannot_Move_Existing_Parents_And_Their_Children_Between_Schools()
    {
        var (options, a, b) = await FixtureAsync();
        await using var db = new LearnAbleDbContext(options, new Scope(a.University.UniversityId, true));
        var major = await db.Majors.SingleAsync(m => m.MajorId == a.Major.MajorId);
        major.DepartmentId = b.Department.DepartmentId;
        await Assert.ThrowsAsync<UniversityAccessException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Anonymous_Writes_Fail_Closed()
    {
        var (options, a, _) = await FixtureAsync();
        await using var db = new LearnAbleDbContext(options, new Scope(null));
        db.Add(new Department { UniversityId = a.University.UniversityId });
        await Assert.ThrowsAsync<UniversityAccessException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Synchronous_Save_Also_Validates_Scope()
    {
        var (options, a, b) = await FixtureAsync();
        using var db = new LearnAbleDbContext(options, new Scope(a.University.UniversityId));
        db.Add(new Department { UniversityId = b.University.UniversityId });
        Assert.Throws<UniversityAccessException>(() => db.SaveChanges());
    }

    [Fact]
    public void Role_Enum_Still_Has_Exactly_Four_Original_Roles()
    {
        Assert.Equal(new[] { "Student", "Lecturer", "Examiner", "Admin" }, Enum.GetNames<UserRole>());
    }

    [Theory]
    [InlineData("Admin", "true", true)]
    [InlineData("Admin", "false", false)]
    [InlineData("Admin", null, false)]
    [InlineData("Admin", "invalid", false)]
    [InlineData("Student", "true", false)]
    [InlineData("Lecturer", "true", false)]
    [InlineData("Examiner", "true", false)]
    public void System_Privileges_Require_Admin_And_Explicit_Flag(string role, string? flag, bool expected)
    {
        var claims = new List<Claim> { new(ClaimTypes.Role, role) };
        if (flag is not null) claims.Add(new Claim(UniversityPrivileges.SuperAdminClaim, flag));
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
        Assert.Equal(expected, UniversityPrivileges.IsSystemAdministrator(principal));
        Assert.False(UniversityPrivileges.IsSystemAdministrator(new ClaimsPrincipal(new ClaimsIdentity(claims))));
    }

    [Theory]
    [InlineData("Admin", true, "true")]
    [InlineData("Admin", false, "false")]
    [InlineData("Lecturer", true, "false")]
    [InlineData("Student", true, "false")]
    [InlineData("Examiner", true, "false")]
    public void Jwt_Never_Grants_System_Privileges_To_Non_Admin(string role, bool flag, string expected)
    {
        var service = new JwtService(Options.Create(new JwtSettings { Secret = new string('x', 64), Issuer = "test", Audience = "test" }));
        var token = new JwtSecurityTokenHandler().ReadJwtToken(service.GenerateAccessToken(Guid.NewGuid(), "User", "a@example.com", role, Guid.NewGuid(), flag));
        Assert.Contains(token.Claims, c => c.Type == UniversityPrivileges.SuperAdminClaim && c.Value == expected);
    }

    [Fact]
    public async Task Ordinary_Admin_Cannot_Remove_Privileged_Flag_And_Modify_That_Account()
    {
        var (options, a, _) = await FixtureAsync();
        var account = new AppUser { UniversityId = a.University.UniversityId, Role = UserRole.Admin, IsSuperAdmin = true };
        await using (var setup = new LearnAbleDbContext(options))
        {
            setup.Add(account);
            await setup.SaveChangesAsync();
        }
        await using var db = new LearnAbleDbContext(options, new Scope(a.University.UniversityId));
        var privileged = await db.AppUsers.SingleAsync(u => u.UserId == account.UserId);
        privileged.IsSuperAdmin = false; privileged.FullName = "attack";
        await Assert.ThrowsAsync<UniversityAccessException>(() => db.SaveChangesAsync());
    }

    [Theory]
    [InlineData(UserRole.Student)]
    [InlineData(UserRole.Lecturer)]
    [InlineData(UserRole.Examiner)]
    public async Task Non_Admin_Cannot_Have_System_Flag_Even_When_Created_By_System_Admin(UserRole role)
    {
        var (options, a, _) = await FixtureAsync();
        await using var db = new LearnAbleDbContext(options, new Scope(a.University.UniversityId, true));
        db.Add(new AppUser { UniversityId = a.University.UniversityId, Role = role, IsSuperAdmin = true });
        await Assert.ThrowsAsync<UniversityAccessException>(() => db.SaveChangesAsync());
    }
}
