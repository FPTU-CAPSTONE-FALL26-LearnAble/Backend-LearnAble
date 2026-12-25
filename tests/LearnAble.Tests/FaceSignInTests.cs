using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using LearnAble.BE.API.Security;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class FaceSignInTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 8, 0, 0, TimeSpan.Zero);
    private static float[] Vector(int index = 0) { var v = new float[128]; v[index] = 1; return v; }
    private static readonly byte[][] Frames = [[1], [2], [3]];
    private sealed class Clock : TimeProvider { public override DateTimeOffset GetUtcNow() => Now; }
    private sealed class EnvironmentInfo(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "tests";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
    private sealed class Actor(Guid user, Guid university) : IUniversityAccessContext
    {
        public Guid? UserId => user; public Guid? UniversityId => university; public string Role => "Student";
        public bool IsSystemAdministrator => false;
    }
    private static FaceVectorProtector Protector() => new(new EphemeralDataProtectionProvider());

    private sealed class Fixture : IAsyncDisposable
    {
        public DbContextOptions<LearnAbleDbContext> Options { get; }
        public LearnAbleDbContext Db { get; }
        public AppUser User { get; } = new() { UserCode = "S1", Email = "s1@example.invalid", FullName = "Student", Role = UserRole.Student };
        public FaceVectorProtector Protector { get; }
        public FaceSignInRepository Repository { get; }
        public FaceSignInSettings Settings { get; } = new() { Enabled = true, AllowUnverifiedLivenessInDevelopment = true };
        public UserPhoto Photo => User.Photo!;
        public FaceSignInConsent Consent { get; private set; } = null!;
        public ExamEnrollment Enrollment { get; private set; } = null!;
        public Fixture(DbContextOptions<LearnAbleDbContext>? options = null, FaceVectorProtector? protector = null)
        {
            Options = options ?? new DbContextOptionsBuilder<LearnAbleDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
            Protector = protector ?? FaceSignInTests.Protector(); Db = new(Options); Repository = new(Db);
        }
        public async Task SeedAsync(bool withConsent = true, bool withEmbedding = true)
        {
            var uni = new University { Name = "Test University", Code = "T" };
            User.University = uni; User.UniversityId = uni.UniversityId;
            User.StudentProfile = new StudentProfile { UserId = User.UserId, AppUser = User };
            User.Photo = new UserPhoto
            {
                UserId = User.UserId,
                User = User,
                Upload = new AccountImportPhoto { UniversityId = uni.UniversityId, Status = "Attached", Bucket = "photos", ObjectKey = "student.jpg" }
            };
            var subject = new Subject { UniversityId = uni.UniversityId, University = uni };
            var exam = new ExamSubject { Subject = subject, SubjectId = subject.SubjectId };
            var schedule = new ExamSchedule
            {
                ExamSubject = exam,
                ExamSubjectId = exam.ExamSubjectId,
                EntryOpensAt = Now.AddMinutes(15),
                EntryClosesAt = Now.AddHours(1),
                Status = ExamScheduleStatus.Published
            };
            Enrollment = new ExamEnrollment
            {
                StudentId = User.UserId,
                Student = User.StudentProfile,
                ExamSchedule = schedule,
                ExamScheduleId = schedule.ExamScheduleId
            };
            Consent = new FaceSignInConsent { UserId = User.UserId, UniversityId = uni.UniversityId, Enabled = true, PolicyVersion = 1, ChangedAt = Now };
            Db.AddRange(User, Enrollment);
            if (withConsent) Db.Add(Consent);
            await Db.SaveChangesAsync();
            if (withEmbedding) await AddEmbeddingAsync(withConsent);
        }
        public async Task AddEmbeddingAsync(bool withConsent = true)
        {
            var consentRevision = withConsent ? Consent.Revision : Guid.Empty;
            Db.Add(new FaceEmbedding
            {
                UserId = User.UserId,
                UniversityId = User.UniversityId!.Value,
                PhotoRevision = Photo.Revision,
                ConsentRevision = consentRevision,
                ModelVersion = Settings.ModelVersion,
                EncryptedVector = Protector.Protect(User.UserId, Photo.Revision, consentRevision, Settings.ModelVersion, Vector())
            });
            await Db.SaveChangesAsync();
        }
        public FaceSignInService Service(string environment = "Development", bool liveness = false)
        {
            var engine = new Mock<IFaceEmbeddingEngine>();
            engine.SetupGet(x => x.Available).Returns(true); engine.SetupGet(x => x.ModelVersion).Returns(Settings.ModelVersion);
            engine.Setup(x => x.ExtractAsync(It.IsAny<byte[]>(), true, It.IsAny<CancellationToken>())).ReturnsAsync(new FaceImageResult("Ok", Vector()));
            var live = new Mock<IFaceLivenessChecker>(); live.SetupGet(x => x.Available).Returns(liveness);
            live.Setup(x => x.CheckAsync(It.IsAny<IReadOnlyList<byte[]>>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(liveness ? FaceLivenessResult.Passed : FaceLivenessResult.NotChecked);
            var pool = new Mock<IFaceInferencePool>();
            pool.SetupGet(x => x.WebEmbedding).Returns(engine.Object); pool.SetupGet(x => x.WebLiveness).Returns(live.Object);
            pool.SetupGet(x => x.BackgroundEmbedding).Returns(engine.Object);
            return new(Repository, engine.Object, live.Object, Protector, Microsoft.Extensions.Options.Options.Create(Settings),
                new EnvironmentInfo(environment), new Actor(User.UserId, User.UniversityId!.Value), new Clock(), pool.Object);
        }
        public ValueTask DisposeAsync() => Db.DisposeAsync();
    }

    [Fact]
    public async Task MatchIssuesOnlyHashedTicketAndNeverChangesExistingSession()
    {
        await using var f = new Fixture(); await f.SeedAsync();
        f.User.ActiveSessionId = Guid.NewGuid(); await f.Db.SaveChangesAsync();
        var before = f.User.ActiveSessionId;
        var result = await f.Service().MatchAsync(Frames, "127.0.0.1", default);
        Assert.Equal(64, result.Ticket.Length); Assert.Equal(Now.AddSeconds(60), result.ExpiresAt);
        Assert.Equal("Student", result.DisplayName); Assert.Equal(before, f.User.ActiveSessionId);
        var stored = await f.Db.Set<FaceSignInTicket>().SingleAsync();
        Assert.NotEqual(result.Ticket, stored.TicketHash);
        Assert.Equal(FaceSignInService.HashTicket(result.Ticket), stored.TicketHash);
        Assert.Empty(f.Db.RefreshTokens);
        Assert.Single(f.Db.Set<FaceSignInAttempt>());
    }

    [Theory]
    [InlineData("absent")]
    [InlineData("checked-out")]
    [InlineData("opted-out")]
    [InlineData("active-attempt")]
    [InlineData("closed")]
    [InlineData("expired")]
    [InlineData("future")]
    [InlineData("inactive")]
    [InlineData("photo-changed")]
    [InlineData("model-changed")]
    [InlineData("school-inactive")]
    [InlineData("reset-required")]
    public async Task IneligibleStudentsNeverEnterCandidateSet(string reason)
    {
        await using var f = new Fixture(); await f.SeedAsync();
        switch (reason)
        {
            case "absent": f.Db.Add(new StudentExamSheet { EnrollmentId = f.Enrollment.EnrollmentId, AttendanceStatus = ExamAttendanceStatus.Absent }); break;
            case "checked-out": f.Db.Add(new StudentExamSheet { EnrollmentId = f.Enrollment.EnrollmentId, CheckedOutAt = Now }); break;
            case "opted-out": f.Consent.Enabled = false; break;
            case "active-attempt": f.Db.Add(new ExamAttempt { EnrollmentId = f.Enrollment.EnrollmentId }); break;
            case "closed": f.Enrollment.ExamSchedule.Status = ExamScheduleStatus.Closed; break;
            case "expired": f.Enrollment.ExamSchedule.EntryClosesAt = Now; break;
            case "future": f.Enrollment.ExamSchedule.EntryOpensAt = Now.AddHours(2); break;
            case "inactive": f.User.Status = UserStatus.Inactive; break;
            case "photo-changed": f.Photo.Revision = Guid.NewGuid(); break;
            case "model-changed": f.Settings.ModelVersion = "new-model"; break;
            case "school-inactive": f.User.University!.Status = UniversityStatus.Inactive; break;
            case "reset-required": f.User.MustChangePassword = true; break;
        }
        await f.Db.SaveChangesAsync();
        Assert.Empty(await f.Repository.CandidatesAsync(Now, 60, 1, f.Settings.ModelVersion, default));
        var error = await Assert.ThrowsAsync<FaceSignInException>(() => f.Service().MatchAsync(Frames, "ip", default));
        Assert.Equal("FACE_NO_MATCH", error.Code); Assert.Empty(f.Db.Set<FaceSignInTicket>());
    }

    [Fact]
    public async Task ProductionCannotUseDevelopmentLivenessBypass()
    {
        await using var f = new Fixture(); await f.SeedAsync();
        Assert.False(f.Service("Production").Available);
        var error = await Assert.ThrowsAsync<FaceSignInException>(() => f.Service("Production").MatchAsync(Frames, "ip", default));
        Assert.Equal("FACE_UNAVAILABLE", error.Code);
        Assert.True(f.Service("Production", true).Available);
    }

    [Fact]
    public async Task SimilarFacesAcrossUniversitiesAreRejectedByMarginRule()
    {
        await using var f = new Fixture(); await f.SeedAsync();
        await using var other = new Fixture(f.Options, f.Protector); await other.SeedAsync();
        Assert.NotEqual(f.User.UniversityId, other.User.UniversityId);
        Assert.Equal(2, (await f.Repository.CandidatesAsync(Now, 60, 1, f.Settings.ModelVersion, default)).Count);
        var error = await Assert.ThrowsAsync<FaceSignInException>(() => f.Service().MatchAsync(Frames, "ip", default));
        Assert.Equal("FACE_NO_MATCH", error.Code); Assert.Empty(f.Db.Set<FaceSignInTicket>());
    }

    [Fact]
    public async Task ExpiredTicketCannotBeConsumed()
    {
        await using var f = new Fixture(); await f.SeedAsync();
        var result = await f.Service().MatchAsync(Frames, "ip", default);
        Assert.False(await f.Repository.ConsumeTicketAsync(FaceSignInService.HashTicket(result.Ticket), result.ExpiresAt, default));
    }

    [Fact]
    public async Task UpdatingPhotoInvalidatesOldVectorAndTicketAndWorkerFencesOldResult()
    {
        await using var f = new Fixture(); await f.SeedAsync();
        await f.Service().MatchAsync(Frames, "ip", default);
        var old = new FaceEmbeddingWork(f.User.UserId, f.User.UniversityId!.Value, f.Photo.Revision, f.Consent.Revision, "photos", "student.jpg");
        f.Photo.Revision = Guid.NewGuid(); await f.Db.SaveChangesAsync();
        Assert.Empty(f.Db.Set<FaceEmbedding>()); Assert.Empty(f.Db.Set<FaceSignInTicket>());
        var worker = new FaceEmbeddingRepository(f.Options);
        Assert.False(await worker.StoreAsync(old, f.Settings.ModelVersion, "old-ciphertext", Now, default));
        var work = Assert.Single(await worker.PendingAsync(f.Settings.ModelVersion, 1, Now, default));
        var encrypted = f.Protector.Protect(work.UserId, work.PhotoRevision, work.ConsentRevision, f.Settings.ModelVersion, Vector());
        Assert.True(await worker.StoreAsync(work, f.Settings.ModelVersion, encrypted, Now, default));
        f.Db.ChangeTracker.Clear();
        Assert.Equal(work.PhotoRevision, (await f.Db.Set<FaceEmbedding>().SingleAsync()).PhotoRevision);
        Assert.Single(await f.Repository.CandidatesAsync(Now, 60, 1, f.Settings.ModelVersion, default));
    }

    [Fact]
    public async Task RevokingConsentRemovesBiometricsAndRejectsWorkerAlreadyInFlight()
    {
        await using var f = new Fixture(); await f.SeedAsync();
        await f.Service().MatchAsync(Frames, "ip", default);
        var work = new FaceEmbeddingWork(f.User.UserId, f.User.UniversityId!.Value, f.Photo.Revision, f.Consent.Revision, "photos", "student.jpg");
        var status = await f.Service().SetConsentAsync(false, 1, default);
        Assert.False(status.Enabled); Assert.Empty(f.Db.Set<FaceEmbedding>()); Assert.Empty(f.Db.Set<FaceSignInTicket>());
        Assert.False(await new FaceEmbeddingRepository(f.Options).StoreAsync(work, f.Settings.ModelVersion, "old", Now, default));
    }

    [Fact]
    public async Task AccountSecurityDeactivationImmediatelyDeletesVectorAndTickets()
    {
        await using var f = new Fixture(); await f.SeedAsync();
        await f.Service().MatchAsync(Frames, "ip", default);
        var staff = new AppUser { UniversityId = f.User.UniversityId, Role = UserRole.Staff, Email = "staff@example.invalid", UserCode = "FSTAFF" };
        f.Db.Add(staff); await f.Db.SaveChangesAsync();
        var original = f.User.Revision;
        f.User.Status = UserStatus.Inactive; f.User.SecurityVersion++; f.User.Revision = Guid.NewGuid();
        await new AccountSecurityRepository(f.Db).SaveAsync(f.User, original, AccountChange.Deactivate, staff.UserId, "test", default);
        Assert.Empty(f.Db.Set<FaceEmbedding>()); Assert.Empty(f.Db.Set<FaceSignInTicket>());
        Assert.Empty(await new FaceEmbeddingRepository(f.Options).PendingAsync(f.Settings.ModelVersion, 1, Now, default));
    }

    [Fact]
    public async Task UnusablePhotoDoesNotKeepGettingSelectedAndModelChangeRebuilds()
    {
        await using var f = new Fixture(); await f.SeedAsync();
        var repo = new FaceEmbeddingRepository(f.Options);
        var work = Assert.Single(await repo.PendingAsync("new-model", 1, Now, default));
        Assert.True(await repo.StoreAsync(work, "new-model", null, Now, default));
        Assert.Empty(await repo.PendingAsync("new-model", 1, Now, default));
        Assert.Empty(await f.Repository.CandidatesAsync(Now, 60, 1, "new-model", default));
    }

    [Fact]
    public async Task StorageFailureBacksOffDurablyWithoutMarkingPhotoUnusable()
    {
        await using var f = new Fixture(); await f.SeedAsync();
        var repo = new FaceEmbeddingRepository(f.Options);
        var work = Assert.Single(await repo.PendingAsync("new-model", 1, Now, default));
        Assert.True(await repo.StoreAsync(work, "new-model", null, Now, default, retry: true));
        Assert.Empty(await repo.PendingAsync("new-model", 1, Now.AddSeconds(30), default));
        Assert.Single(await repo.PendingAsync("new-model", 1, Now.AddMinutes(1), default));
        f.Settings.ModelVersion = "new-model";
        Assert.Equal("Processing", (await f.Service().GetStatusAsync(default)).PhotoStatus);
    }

    [Fact]
    public void EncryptionIsBoundToUserPhotoConsentAndModel()
    {
        var protector = Protector(); var user = Guid.NewGuid(); var photo = Guid.NewGuid(); var consent = Guid.NewGuid();
        var encrypted = protector.Protect(user, photo, consent, "model", Vector());
        Assert.Equal(Vector(), protector.Unprotect(user, photo, consent, "model", encrypted));
        Assert.Throws<CryptographicException>(() => protector.Unprotect(Guid.NewGuid(), photo, consent, "model", encrypted));
        Assert.Throws<CryptographicException>(() => protector.Unprotect(user, Guid.NewGuid(), consent, "model", encrypted));
        Assert.Throws<CryptographicException>(() => protector.Unprotect(user, photo, Guid.NewGuid(), "model", encrypted));
        Assert.Throws<CryptographicException>(() => protector.Unprotect(user, photo, consent, "other", encrypted));
    }

    [Fact]
    public async Task ConfirmConsumesTicketOnceAndUsesNormalSessionIssuance()
    {
        await using var f = new Fixture(); await f.SeedAsync();
        var ticket = await f.Service().MatchAsync(Frames, "ip", default);
        var users = new Mock<IAuthenticationRepository<AppUser>>(); users.Setup(x => x.GetByIdAsync(f.User.UserId)).ReturnsAsync(f.User);
        var refresh = new Mock<IRefreshTokenRepository>(); var jwt = new Mock<IJwtService>();
        jwt.Setup(x => x.GenerateRefreshToken()).Returns("test-refresh");
        var auth = new AuthService(users.Object, refresh.Object, jwt.Object, Options.Create(new JwtSettings()), time: new Clock(),
            faceRepository: f.Repository, faceService: f.Service(), faceSettings: Options.Create(f.Settings));
        Assert.NotNull(await auth.ConfirmFaceAsync(ticket.Ticket, "ip", default));
        Assert.Null(await auth.ConfirmFaceAsync(ticket.Ticket, "ip", default));
        refresh.Verify(x => x.AddAsync(It.IsAny<RefreshToken>()), Times.Once);
    }

    [Fact]
    public async Task AttemptStartingBetweenMatchAndConfirmDoesNotReplaceSession()
    {
        await using var f = new Fixture(); await f.SeedAsync();
        var ticket = await f.Service().MatchAsync(Frames, "ip", default);
        f.Db.Add(new ExamAttempt { EnrollmentId = f.Enrollment.EnrollmentId }); await f.Db.SaveChangesAsync();
        var users = new Mock<IAuthenticationRepository<AppUser>>(); users.Setup(x => x.GetByIdAsync(f.User.UserId)).ReturnsAsync(f.User);
        var refresh = new Mock<IRefreshTokenRepository>();
        var auth = new AuthService(users.Object, refresh.Object, Mock.Of<IJwtService>(), Options.Create(new JwtSettings()), time: new Clock(),
            faceRepository: f.Repository, faceService: f.Service(), faceSettings: Options.Create(f.Settings));
        Assert.Null(await auth.ConfirmFaceAsync(ticket.Ticket, "ip", default));
        refresh.Verify(x => x.SetActiveSessionAsync(It.IsAny<Guid>(), It.IsAny<Guid>()), Times.Never);
    }

    [Fact]
    public async Task DisabledEndpointsReturnStableErrorAndConsentRequiresStudent()
    {
        using var factory = new AudioApiFactory(); using var client = factory.CreateClient();
        using var confirm = await client.PostAsJsonAsync("/api/v1/auth/face/confirm", new { ticket = new string('A', 64) });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, confirm.StatusCode);
        Assert.Contains("FACE_UNAVAILABLE", await confirm.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/me/face-sign-in")).StatusCode);
    }

    [Fact]
    public async Task FaceRateLimitDoesNotAffectPasswordLogin()
    {
        using var factory = new AudioApiFactory(); using var client = factory.CreateClient();
        for (var i = 0; i < 200; i++)
        {
            using var response = await client.PostAsJsonAsync("/api/v1/auth/face/confirm", new { ticket = new string('A', 64) });
            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        }
        using var limited = await client.PostAsJsonAsync("/api/v1/auth/face/confirm", new { ticket = new string('A', 64) });
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.Contains("FACE_RATE_LIMITED", await limited.Content.ReadAsStringAsync());
        using var password = await client.PostAsJsonAsync("/api/v1/auth/login", new { identifier = "missing-face-test-user", password = "incorrect" });
        Assert.Equal(HttpStatusCode.Unauthorized, password.StatusCode);
    }

    [Fact]
    public async Task StudentCanRevokeOwnConsentThroughApiAndStaffCannotEnableIt()
    {
        await using var f = new Fixture(); await f.SeedAsync();
        using var factory = new AudioApiFactory(f.Options); using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", StaffManagementApiTests.Token(f.User));
        using var get = await client.GetAsync("/api/v1/me/face-sign-in");
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        using var revoke = await client.PutAsJsonAsync("/api/v1/me/face-sign-in", new { enabled = false, policyVersion = 1 });
        Assert.True(revoke.StatusCode == HttpStatusCode.OK, await revoke.Content.ReadAsStringAsync());
        Assert.Empty(f.Db.Set<FaceEmbedding>());
        var staff = new AppUser
        {
            UniversityId = f.User.UniversityId,
            Role = UserRole.Staff,
            Email = "face-staff@example.invalid",
            UserCode = "FACE_STAFF"
        };
        f.Db.Add(staff); await f.Db.SaveChangesAsync();
        client.DefaultRequestHeaders.Authorization = new("Bearer", StaffManagementApiTests.Token(staff));
        using var denied = await client.PutAsJsonAsync("/api/v1/me/face-sign-in", new { enabled = true, policyVersion = 1 });
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
    }
}
