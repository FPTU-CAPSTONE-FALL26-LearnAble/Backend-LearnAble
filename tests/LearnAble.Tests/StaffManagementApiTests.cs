using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.DependencyInjection;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;
namespace LearnAble.BE.Tests;

public sealed class StaffManagementApiTests : IDisposable
{
    private readonly AudioApiFactory _factory;
    private readonly bool _ownsFactory;
    private readonly HttpClient _client;
    internal const string Password = "Original-Password-123";
    public StaffManagementApiTests() : this(new AudioApiFactory(), true) { }
    internal StaffManagementApiTests(AudioApiFactory factory) : this(factory, false) { }
    private StaffManagementApiTests(AudioApiFactory factory, bool ownsFactory)
    {
        _factory = factory; _ownsFactory = ownsFactory; _client = factory.CreateClient();
    }
    internal async Task<AppUser> User(UserRole role, Guid? university = null)
    {
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var user = new AppUser { UniversityId = role == UserRole.Admin ? null : university ?? await db.Universities.Select(u => u.UniversityId).FirstAsync(),
            Role = role, FullName = "Staff API " + role, UserCode = Guid.NewGuid().ToString("N")[..15], Email = $"{Guid.NewGuid():N}@example.com",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(Password) };
        db.Add(user); await db.SaveChangesAsync(); return user;
    }
    internal static string Token(AppUser actor) => new JwtService(Options.Create(new JwtSettings { Secret = AudioApiFactory.Secret,
        Issuer = "AudioTests", Audience = "AudioTests", AccessTokenExpiryMinutes = 60 }))
        .GenerateAccessToken(actor.UserId, actor.FullName, actor.Email, actor.Role.ToString(), actor.UniversityId, actor.SecurityVersion, actor.MustChangePassword);
    internal Task<HttpResponseMessage> Send(HttpMethod method, string path, AppUser actor, object? body = null, string? tag = null, string? token = null)
    {
        var request = new HttpRequestMessage(method, "/api/v1" + path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token ?? Token(actor));
        if (body is not null) request.Content = JsonContent.Create(body);
        if (tag is not null) request.Headers.TryAddWithoutValidation("If-Match", tag);
        return _client.SendAsync(request);
    }
    internal Task<HttpResponseMessage> Anonymous(string path, object body) => _client.PostAsJsonAsync("/api/v1" + path, body);
    internal static Task<JsonElement> Data(HttpResponseMessage response) => ExamGradingApiTests.Data(response);
    internal static string Tag(HttpResponseMessage response) => response.Headers.ETag!.Tag;
    internal async Task<string> UserTag(AppUser staff, AppUser target) => Tag(await Send(HttpMethod.Get, $"/users/{target.UserId}", staff));
    private async Task<string> EmailedPassword(Guid id)
    {
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var queued = await db.Set<CredentialEmail>().OrderByDescending(x => x.CreatedAt).FirstAsync(x => x.UserId == id);
        var protector = _factory.Services.GetRequiredService<LearnAble.BE.Services.Interfaces.IEmailPayloadProtector>();
        return JsonSerializer.Deserialize<CredentialEmailPayload>(protector.Unprotect(queued.Id, queued.EncryptedPayload!))!.Secret;
    }

    [Fact]
    public async Task AdminCannotCreateStaffForInactiveUniversity()
    {
        var admin = await User(UserRole.Admin);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var university = new University
        {
            Code = Guid.NewGuid().ToString("N")[..16], Name = "Inactive university", ShortName = "Inactive",
            NameEn = "Inactive university", Subdomain = Guid.NewGuid().ToString("N"),
            EmailDomain = Guid.NewGuid().ToString("N") + ".invalid", Status = UniversityStatus.Inactive
        };
        db.Add(university);
        await db.SaveChangesAsync();
        var code = Guid.NewGuid().ToString("N")[..16];
        var email = code + "@example.invalid";

        using var response = await Send(HttpMethod.Post, "/users", admin, new
        {
            universityId = university.UniversityId, fullName = "New Staff", userCode = code, email, role = "Staff"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Activate the university", await response.Content.ReadAsStringAsync());
        Assert.False(await db.AppUsers.AnyAsync(u => u.Email == email));
        Assert.False(await db.Set<CredentialEmail>().AnyAsync(e => e.Recipient == email));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StaffCredentialDeliveryChecksUniversityAtSendTime(bool deactivateBeforeSending)
    {
        var admin = await User(UserRole.Admin);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var university = new University
        {
            Code = Guid.NewGuid().ToString("N")[..16], Name = "Delivery university", ShortName = "Delivery",
            NameEn = "Delivery university", Subdomain = Guid.NewGuid().ToString("N"),
            EmailDomain = Guid.NewGuid().ToString("N") + ".invalid"
        };
        db.Add(university);
        await db.SaveChangesAsync();
        var code = Guid.NewGuid().ToString("N")[..16];
        using var response = await Send(HttpMethod.Post, "/users", admin, new
        {
            universityId = university.UniversityId, fullName = "Delivery Staff", userCode = code,
            email = code + "@example.invalid", role = "Staff"
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = (await Data(response)).GetProperty("userId").GetGuid();
        if (deactivateBeforeSending)
        {
            university.Status = UniversityStatus.Inactive;
            await db.SaveChangesAsync();
        }
        var sender = new Mock<ICredentialEmailSender>();
        sender.Setup(s => s.SendAsync(It.IsAny<string>(), It.IsAny<CredentialEmailContent>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("test-message");
        await using var repository = new CredentialMailRepository(_factory.DatabaseOptions);
        var processor = new CredentialEmailProcessor(repository,
            _factory.Services.GetRequiredService<IEmailPayloadProtector>(), sender.Object,
            Options.Create(new CredentialEmailSettings { Enabled = true }), TimeProvider.System,
            NullLogger<CredentialEmailProcessor>.Instance);

        Assert.True(await processor.ProcessAsync(default));

        var email = await db.Set<CredentialEmail>().SingleAsync(e => e.UserId == id);
        Assert.Equal(deactivateBeforeSending ? "Cancelled" : "Sent", email.Status);
        Assert.Null(email.EncryptedPayload);
        sender.Verify(s => s.SendAsync(It.IsAny<string>(), It.IsAny<CredentialEmailContent>(), It.IsAny<CancellationToken>()),
            Times.Exactly(deactivateBeforeSending ? 0 : 1));
    }

    [Fact]
    public async Task MeReturnsCurrentUserCodeFromDatabaseWithExistingToken()
    {
        var student = await User(UserRole.Student);
        var token = Token(student);
        var initial = await Data(await Send(HttpMethod.Get, "/auth/me", student, token: token));
        Assert.Equal(student.UserCode, initial.GetProperty("userCode").GetString());
        Assert.Equal(student.UserId, initial.GetProperty("userId").GetGuid());
        Assert.Equal(student.FullName, initial.GetProperty("fullName").GetString());
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var stored = await db.AppUsers.SingleAsync(user => user.UserId == student.UserId);
            stored.UserCode = "SE1234";
            await db.SaveChangesAsync();
        }
        var refreshed = await Data(await Send(HttpMethod.Get, "/auth/me", student, token: token));
        Assert.Equal("SE1234", refreshed.GetProperty("userCode").GetString());
        Assert.Equal(student.UserId, refreshed.GetProperty("userId").GetGuid());
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/v1/auth/me")).StatusCode);
    }

    [Fact]
    public async Task ManualCreationEmailsGeneratedPasswordAndDeliveryManagementIsUniversityScoped()
    {
        Assert.DoesNotContain(_factory.Services.GetServices<Microsoft.Extensions.Hosting.IHostedService>(),
            service => service is CredentialEmailWorker);
        var staff = await User(UserRole.Staff);
        var code = Guid.NewGuid().ToString("N")[..16];
        var email = $"{code}@example.invalid";
        var created = await Send(HttpMethod.Post, "/users", staff, new { fullName = "Created recipient", userCode = code, email, role = "Student" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await Data(created)).GetProperty("userId").GetGuid();
        var password = await EmailedPassword(id);
        Assert.Equal(8, password.Length); Assert.DoesNotContain(password, await created.Content.ReadAsStringAsync());
        var login = await Data(await Anonymous("/auth/login", new { identifier = email, password }));
        Assert.False(login.GetProperty("mustChangePassword").GetBoolean());
        var path = $"/users/{id}/credentials";
        Assert.Equal("Pending", (await Data(await Send(HttpMethod.Get, path + "/delivery", staff))).GetProperty("status").GetString());
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var foreign = await User(UserRole.Staff, await db.Universities.Where(x => x.UniversityId != staff.UniversityId).Select(x => x.UniversityId).FirstAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, path + "/delivery", foreign)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Post, path + "/resend", foreign)).StatusCode);
        var queued = await db.Set<CredentialEmail>().SingleAsync(x => x.UserId == id);
        queued.Status = "Failed"; queued.Attempts = 5; await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.Accepted, (await Send(HttpMethod.Post, path + "/resend", staff)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Post, path + "/resend", staff)).StatusCode);
        await db.Entry(queued).ReloadAsync(); Assert.Equal("Pending", queued.Status); Assert.Equal(0, queued.Attempts);
        Assert.Equal(password, await EmailedPassword(id));
    }

    [Fact]
    public async Task Reset_Emails_Generated_Password_And_Revokes_Access_And_Refresh_Without_Forced_Change()
    {
        var staff = await User(UserRole.Staff);
        var student = await User(UserRole.Student, staff.UniversityId);
        var login = await Data(await Anonymous("/auth/login", new { identifier = student.Email, password = Password }));
        var oldAccess = login.GetProperty("accessToken").GetString()!;
        var oldRefresh = login.GetProperty("refreshToken").GetString()!;
        var path = $"/users/{student.UserId}/reset-password";
        var body = new { temporaryPassword = "Temporary-Password-456", reason = "Verified identity" };
        Assert.Equal((HttpStatusCode)428, (await Send(HttpMethod.Post, path, staff, body)).StatusCode);
        var tag = await UserTag(staff, student);
        var reset = await Send(HttpMethod.Post, path, staff, body, tag);
        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);
        Assert.DoesNotContain(body.temporaryPassword, await reset.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await Send(HttpMethod.Post, path, staff, body, tag)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(HttpMethod.Get, "/auth/me", student, token: oldAccess)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Anonymous("/auth/refresh-token", new { refreshToken = oldRefresh })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Anonymous("/auth/login", new { identifier = student.Email, password = Password })).StatusCode);
        var generatedPassword = await EmailedPassword(student.UserId);
        Assert.Equal(8, generatedPassword.Length);
        Assert.DoesNotContain(generatedPassword, await reset.Content.ReadAsStringAsync());
        var forcedLogin = await Data(await Anonymous("/auth/login", new { identifier = student.Email, password = generatedPassword }));
        Assert.False(forcedLogin.GetProperty("mustChangePassword").GetBoolean());
        var forcedAccess = forcedLogin.GetProperty("accessToken").GetString()!;
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Get, "/auth/me", student, token: forcedAccess)).StatusCode);
        var forbidden = await Send(HttpMethod.Get, "/subjects", student, token: forcedAccess);
        Assert.Equal(HttpStatusCode.OK, forbidden.StatusCode);
        var changed = await Send(HttpMethod.Post, "/auth/change-password", student,
            new { currentPassword = generatedPassword, newPassword = "Personal-Password-789" }, token: forcedAccess);
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(HttpMethod.Get, "/auth/me", student, token: forcedAccess)).StatusCode);
        var after = await Data(await Anonymous("/auth/login", new { identifier = student.Email, password = "Personal-Password-789" }));
        Assert.False(after.GetProperty("mustChangePassword").GetBoolean());
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var audits = await db.AuditLogs.Where(a => a.EntityId == student.UserId).ToListAsync();
        Assert.Equal(2, audits.Count);
        Assert.All(audits, a => { Assert.DoesNotContain(body.temporaryPassword, a.Changes); Assert.DoesNotContain("PasswordHash", a.Changes); });
    }

    [Fact]
    public async Task Activate_Is_Idempotent_Reset_Does_Not_Activate_And_Managed_Roles_Are_Scoped()
    {
        var staff = await User(UserRole.Staff);
        var student = await User(UserRole.Student, staff.UniversityId);
        var admin = await User(UserRole.Admin, staff.UniversityId);
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var stored = await db.AppUsers.SingleAsync(u => u.UserId == student.UserId); stored.Status = UserStatus.Inactive; await db.SaveChangesAsync();
        }
        var reset = await Send(HttpMethod.Post, $"/users/{student.UserId}/reset-password", staff,
            new { temporaryPassword = "Temporary-Password-456", reason = "Verified" }, await UserTag(staff, student));
        Assert.Equal("Inactive", (await Data(reset)).GetProperty("status").GetString());
        var active = await Send(HttpMethod.Patch, $"/users/{student.UserId}/activate", staff, tag: Tag(reset));
        Assert.Equal(HttpStatusCode.OK, active.StatusCode);
        var repeat = await Send(HttpMethod.Patch, $"/users/{student.UserId}/activate", staff, tag: Tag(active));
        Assert.Equal(Tag(active), Tag(repeat));
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Post, $"/users/{staff.UserId}/reset-password", staff,
            new { temporaryPassword = "Temporary-Password-456", reason = "No" }, await UserTag(staff, staff))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Patch, $"/users/{student.UserId}/activate", admin, tag: Tag(active))).StatusCode);
        var adminReset = await Send(HttpMethod.Post, $"/users/{staff.UserId}/reset-password", admin,
            new { temporaryPassword = "New-Staff-Password-123", reason = "Verified Staff" }, await UserTag(admin, staff));
        Assert.Equal(HttpStatusCode.OK, adminReset.StatusCode);
        await using var check = new LearnAbleDbContext(_factory.DatabaseOptions);
        var foreignUniversity = await check.Universities.Where(u => u.UniversityId != staff.UniversityId).Select(u => u.UniversityId).FirstAsync();
        var foreign = await User(UserRole.Student, foreignUniversity);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(HttpMethod.Get, $"/users/{foreign.UserId}", staff)).StatusCode); // revoked staff session
    }

    [Fact]
    public async Task Role_Correction_Rejects_Profile_And_Privileged_Roles()
    {
        var staff = await User(UserRole.Staff);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var profile = await db.StudentProfiles.Include(p => p.AppUser).FirstAsync(p => p.AppUser.UniversityId == staff.UniversityId);
        var path = $"/users/{profile.UserId}/role";
        var response = await Send(HttpMethod.Patch, path, staff, new { role = "Lecturer", reason = "Created incorrectly" }, await UserTag(staff, profile.AppUser));
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("ROLE_CHANGE_NOT_ALLOWED", await response.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Patch, path, staff, new { role = "Staff", reason = "No" }, await UserTag(staff, profile.AppUser))).StatusCode);
    }

    [Fact]
    public async Task Policy_Read_Is_Virtual_Write_Is_Scoped_And_Requires_Current_ETag()
    {
        await using var setup = new LearnAbleDbContext(_factory.DatabaseOptions);
        var code = "P" + Guid.NewGuid().ToString("N")[..12];
        var school = new University { Code = code, Name = "Policy test", ShortName = code, NameEn = "Policy test", Subdomain = code, EmailDomain = code + ".test" };
        setup.Add(school); await setup.SaveChangesAsync();
        var staff = await User(UserRole.Staff, school.UniversityId);
        var examiner = await User(UserRole.Examiner, staff.UniversityId);
        var path = $"/universities/{staff.UniversityId}/default-exam-policy";
        var before = await Send(HttpMethod.Get, path, examiner);
        Assert.False((await Data(before)).GetProperty("isConfigured").GetBoolean());
        var body = new { defaultDurationMinutes = 90, shuffleQuestions = true, shuffleOptions = true, scoringPolicy = "AllOrNothing", cameraRequired = true, cameraUnavailablePolicy = "AllowWithFlag" };
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Put, path, examiner, body, Tag(before))).StatusCode);
        Assert.Equal((HttpStatusCode)428, (await Send(HttpMethod.Put, path, staff, body)).StatusCode);
        var saved = await Send(HttpMethod.Put, path, staff, body, Tag(before));
        var data = await Data(saved);
        Assert.True(data.GetProperty("isConfigured").GetBoolean());
        Assert.Equal(90, data.GetProperty("defaultDurationMinutes").GetInt32());
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await Send(HttpMethod.Put, path, staff, body, Tag(before))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Put, path, staff, new { defaultDurationMinutes = 90 }, Tag(saved))).StatusCode);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var foreign = await db.Universities.Where(u => u.UniversityId != staff.UniversityId).Select(u => u.UniversityId).FirstAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/universities/{foreign}/default-exam-policy", staff)).StatusCode);
    }

    [Fact]
    public async Task Curriculum_Subjects_Replace_Clear_And_Reject_Non_Draft_And_Foreign_Subjects()
    {
        var staff = await User(UserRole.Staff);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var major = await db.Majors.Include(m => m.Department).FirstAsync(m => m.Department.UniversityId == staff.UniversityId);
        var curriculum = new Curriculum { MajorId = major.MajorId, CurriculumCode = "T" + Guid.NewGuid().ToString("N")[..12], CurriculumName = "Draft test" };
        db.Add(curriculum); await db.SaveChangesAsync();
        var subject = await db.Subjects.FirstAsync(s => s.UniversityId == staff.UniversityId && s.IsActive);
        var path = $"/curriculums/{curriculum.CurriculumId}/subjects";
        var before = await Send(HttpMethod.Get, path, staff);
        var saved = await Send(HttpMethod.Put, path, staff, new { subjectIds = new[] { subject.SubjectId } }, Tag(before));
        var data = await Data(saved);
        Assert.Equal(subject.SubjectCode, data.GetProperty("subjects")[0].GetProperty("subjectCode").GetString());
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await Send(HttpMethod.Put, path, staff, new { subjectIds = Array.Empty<Guid>() }, Tag(before))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Put, path, staff, new { subjectIds = new[] { subject.SubjectId, subject.SubjectId } }, Tag(saved))).StatusCode);
        var foreign = new Subject { UniversityId = await db.Universities.Where(u => u.UniversityId != staff.UniversityId).Select(u => u.UniversityId).FirstAsync(),
            SubjectCode = "X" + Guid.NewGuid().ToString("N")[..10], SubjectNameEn = "Foreign" };
        db.Add(foreign); await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Put, path, staff, new { subjectIds = new[] { foreign.SubjectId } }, Tag(saved))).StatusCode);
        var clear = await Send(HttpMethod.Put, path, staff, new { subjectIds = Array.Empty<Guid>() }, Tag(saved));
        Assert.Empty((await Data(clear)).GetProperty("subjects").EnumerateArray());
        await db.Entry(curriculum).ReloadAsync();
        curriculum.Status = CurriculumStatus.Active; await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Put, path, staff, new { subjectIds = Array.Empty<Guid>() }, Tag(clear))).StatusCode);
    }

    [Fact]
    public async Task Academic_Update_Preserves_Preferences_And_Rejects_Mismatched_Major()
    {
        var staff = await User(UserRole.Staff);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var original = await db.StudentProfiles.Include(p => p.AppUser).FirstAsync(p => p.AppUser.UniversityId == staff.UniversityId);
        var student = await User(UserRole.Student, staff.UniversityId);
        var profile = new StudentProfile { UserId = student.UserId, MajorId = original.MajorId, CurriculumId = original.CurriculumId, IntakeYear = original.IntakeYear,
            VoiceCode = "original-voice", FontSize = 20, EnrollmentStatus = original.EnrollmentStatus };
        db.Add(profile); await db.SaveChangesAsync();
        var path = $"/studentprofiles/{profile.UserId}";
        var before = await Send(HttpMethod.Get, path, staff);
        var body = new { majorId = profile.MajorId, curriculumId = profile.CurriculumId, intakeYear = 2025 };
        var saved = await Send(HttpMethod.Put, path, staff, body, Tag(before));
        Assert.Equal(2025, (await Data(saved)).GetProperty("intakeYear").GetInt32());
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await Send(HttpMethod.Put, path, staff, body, Tag(before))).StatusCode);
        await using var check = new LearnAbleDbContext(_factory.DatabaseOptions);
        var after = await check.StudentProfiles.SingleAsync(p => p.UserId == profile.UserId);
        Assert.Equal(profile.VoiceCode, after.VoiceCode); Assert.Equal(profile.FontSize, after.FontSize);
        Assert.Equal(profile.EnrollmentStatus, after.EnrollmentStatus);
        var curriculumYear = await check.Curriculums.Where(c => c.CurriculumId == profile.CurriculumId).Select(c => c.IntakeYear).SingleAsync();
        var derived = await Send(HttpMethod.Put, path, staff,
            new { majorId = profile.MajorId, curriculumId = profile.CurriculumId }, Tag(saved));
        Assert.Equal(HttpStatusCode.OK, derived.StatusCode);
        Assert.Equal(curriculumYear, (await Data(derived)).GetProperty("intakeYear").GetInt32());
        var foreignDepartment = new Department { UniversityId = await db.Universities.Where(u => u.UniversityId != staff.UniversityId).Select(u => u.UniversityId).FirstAsync(),
            DepartmentCode = "X" + Guid.NewGuid().ToString("N")[..10], DepartmentName = "Foreign" };
        var foreignMajor = new Major { DepartmentId = foreignDepartment.DepartmentId, MajorCode = "X" + Guid.NewGuid().ToString("N")[..10], MajorName = "Foreign" };
        db.AddRange(foreignDepartment, foreignMajor); await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Put, path, staff,
            new { majorId = foreignMajor.MajorId, curriculumId = profile.CurriculumId, intakeYear = 2025 }, Tag(derived))).StatusCode);
    }
    [Fact]
    public async Task Preference_Changes_Do_Not_Invalidate_Academic_ETag_And_Active_Attempts_Block_Editing()
    {
        using var attempts = new ExamAttemptTests(_factory);
        var scenario = await attempts.SetupAsync();
        var freshStudent = await User(UserRole.Student, scenario.Student.UniversityId);
        await using (var setup = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var original = await setup.StudentProfiles.SingleAsync(p => p.UserId == scenario.Student.UserId);
            setup.StudentProfiles.Add(new StudentProfile { UserId = freshStudent.UserId, MajorId = original.MajorId, CurriculumId = original.CurriculumId, IntakeYear = original.IntakeYear });
            var enrollment = await setup.ExamEnrollments.SingleAsync(e => e.EnrollmentId == scenario.EnrollmentId);
            enrollment.StudentId = freshStudent.UserId;
            await setup.SaveChangesAsync();
        }
        scenario = scenario with { Student = freshStudent };
        var staff = await User(UserRole.Staff, scenario.Student.UniversityId);
        var path = $"/studentprofiles/{scenario.Student.UserId}";
        var before = await Send(HttpMethod.Get, path, staff);
        var preference = await Send(HttpMethod.Put, "/studentprofiles/me/preferences", scenario.Student,
            new { voiceCode = "demo", speechRate = 1.2m, fontSize = 22, zoomPercent = 125, contrastTheme = "Dark", preferredInputMethod = "Keyboard", audioFeedbackEnabled = true });
        Assert.Equal(HttpStatusCode.OK, preference.StatusCode);
        Assert.Equal(Tag(before), Tag(await Send(HttpMethod.Get, path, staff)));
        var current = await Data(before);
        var body = new { majorId = current.GetProperty("majorId").GetGuid(), curriculumId = current.GetProperty("curriculumId").GetGuid(), intakeYear = 2026 };
        var update = await Send(HttpMethod.Put, path, staff, body, Tag(before));
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await attempts.StartAsync(scenario)).StatusCode);
        var blocked = await Send(HttpMethod.Put, path, staff, body, Tag(update));
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        Assert.Contains("STUDENT_EXAM_ACTIVE", await blocked.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Admin_Can_Change_Own_Password_And_Deactivation_Revokes_Managed_Sessions()
    {
        var admin = await User(UserRole.Admin);
        var selfChange = await Send(HttpMethod.Post, "/auth/change-password", admin,
            new { currentPassword = Password, newPassword = "New-Admin-Password-456" });
        Assert.Equal(HttpStatusCode.OK, selfChange.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(HttpMethod.Get, "/auth/me", admin)).StatusCode);
        var staff = await User(UserRole.Staff);
        var target = await User(UserRole.Student, staff.UniversityId);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Patch, $"/users/{target.UserId}/deactivate", staff)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(HttpMethod.Get, "/auth/me", target)).StatusCode);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var foreign = await User(UserRole.Student, await db.Universities.Where(u => u.UniversityId != staff.UniversityId).Select(u => u.UniversityId).FirstAsync());
        var forgedTag = $"\"{foreign.UserId:N}-{Guid.Empty:N}\"";
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Patch, $"/users/{foreign.UserId}/activate", staff, tag: forgedTag)).StatusCode);
    }

    [Theory]
    [InlineData("short")]
    [InlineData("12345678\n")]
    [InlineData("ááááááááááááááááááááááááááááááááááááá")]
    public async Task Reset_Ignores_Client_Password_And_Generates_Its_Own(string password)
    {
        var staff = await User(UserRole.Staff);
        var target = await User(UserRole.Student, staff.UniversityId);
        var response = await Send(HttpMethod.Post, $"/users/{target.UserId}/reset-password", staff,
            new { temporaryPassword = password, reason = "Verified" }, await UserTag(staff, target));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var stored = await db.AppUsers.SingleAsync(u => u.UserId == target.UserId);
        Assert.Equal(1, stored.SecurityVersion);
        var generated = await EmailedPassword(target.UserId);
        Assert.Equal(8, generated.Length);
        Assert.NotEqual(password, generated);
        Assert.True(BCrypt.Net.BCrypt.Verify(generated, stored.PasswordHash));
        Assert.False(stored.MustChangePassword);
        Assert.True(await db.AuditLogs.AnyAsync(a => a.EntityId == target.UserId));
    }

    [Fact]
    public async Task Role_Correction_Also_Rejects_Authored_Data_Without_A_Profile()
    {
        var staff = await User(UserRole.Staff);
        var lecturer = await User(UserRole.Lecturer, staff.UniversityId);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        db.Questions.Add(new Question { TopicId = await db.Topics.Where(t => t.Subject.UniversityId == staff.UniversityId).Select(t => t.TopicId).FirstAsync(),
            ExamTypeId = await db.ExamTypes.Select(t => t.ExamTypeId).FirstAsync(), CreatedBy = lecturer.UserId,
            CreatorRole = UserRole.Lecturer, Content = "Authored question without a lecturer profile" });
        await db.SaveChangesAsync();
        Assert.False(await db.LecturerProfiles.AnyAsync(p => p.UserId == lecturer.UserId));
        var blocked = await Send(HttpMethod.Patch, $"/users/{lecturer.UserId}/role", staff,
            new { role = "Examiner", reason = "Incorrect role" }, await UserTag(staff, lecturer));
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        Assert.Contains("ROLE_CHANGE_NOT_ALLOWED", await blocked.Content.ReadAsStringAsync());
    }

    private sealed record StaleScope(Guid? UniversityId, Guid? UserId, string? Role, long? SecurityVersion)
        : LearnAble.BE.Repositories.Tenancy.IUniversityContext
    {
        public bool IsSystemAdministrator => false;
    }

    [Fact]
    public async Task A_Request_With_An_Already_Revoked_Session_Cannot_Save_Business_Data()
    {
        var staff = await User(UserRole.Staff);
        await using (var adminDb = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var stored = await adminDb.AppUsers.SingleAsync(u => u.UserId == staff.UserId);
            stored.SecurityVersion = 1;
            await adminDb.SaveChangesAsync();
        }
        await using var pendingRequest = new LearnAbleDbContext(_factory.DatabaseOptions,
            new StaleScope(staff.UniversityId, staff.UserId, "Staff", 0));
        pendingRequest.Subjects.Add(new Subject { UniversityId = staff.UniversityId!.Value, SubjectCode = "STALE", SubjectNameEn = "Should not save" });
        await Assert.ThrowsAsync<LearnAble.BE.Repositories.Tenancy.UniversityAccessException>(() => pendingRequest.SaveChangesAsync());
        await using var check = new LearnAbleDbContext(_factory.DatabaseOptions);
        Assert.False(await check.Subjects.AnyAsync(subject => subject.SubjectCode == "STALE"));
    }

    public void Dispose() { _client.Dispose(); if (_ownsFactory) _factory.Dispose(); }
}
