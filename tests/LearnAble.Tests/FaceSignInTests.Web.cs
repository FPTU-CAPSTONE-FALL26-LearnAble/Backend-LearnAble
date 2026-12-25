using System.Net;
using System.Net.Http.Json;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class FaceSignInTests
{
    private static void EnableWeb(Fixture f)
    {
        f.Settings.Web.Enabled = true; f.Settings.Web.Threshold = .45; f.Settings.Web.Margin = .10;
    }
    private static AuthService Auth(Fixture f, IFaceSignInRepository? repository = null)
    {
        var users = new Mock<IAuthenticationRepository<AppUser>>(); users.Setup(x => x.GetByIdAsync(f.User.UserId)).ReturnsAsync(f.User);
        var jwt = new Mock<IJwtService>(); jwt.Setup(x => x.GenerateRefreshToken()).Returns("test-refresh");
        return new AuthService(users.Object, Mock.Of<IRefreshTokenRepository>(), jwt.Object, Options.Create(new JwtSettings()),
            time: new Clock(), faceRepository: repository ?? f.Repository, faceService: f.Service(), faceSettings: Options.Create(f.Settings));
    }

    [Fact]
    public async Task WebWithoutExamSignsInAndCannotUseTicketOnExamEndpoint()
    {
        await using var f = new Fixture(); await f.SeedAsync(withConsent: false); EnableWeb(f);
        f.Enrollment.Status = ExamEnrollmentStatus.Cancelled; await f.Db.SaveChangesAsync();
        Assert.Equal("FACE_NO_MATCH", (await Assert.ThrowsAsync<FaceSignInException>(() => f.Service().MatchAsync(Frames, "ip", default))).Code);
        var match = await f.Service().MatchWebAsync(Frames, "ip", default);
        Assert.Equal(f.User.UserCode, match.UserCode);
        Assert.Equal("Web", (await f.Db.Set<FaceSignInTicket>().SingleAsync()).Purpose);
        var auth = Auth(f);
        Assert.Null(await auth.ConfirmFaceAsync(match.Ticket, "ip", default));
        Assert.NotNull(await auth.ConfirmWebFaceAsync(match.Ticket, "ip", default));
        Assert.Null(await auth.ConfirmWebFaceAsync(match.Ticket, "ip", default));
    }

    [Fact]
    public async Task ExamTicketCannotBecomeWebTicketAfterEntryWindowCloses()
    {
        await using var f = new Fixture(); await f.SeedAsync(); EnableWeb(f);
        var match = await f.Service().MatchAsync(Frames, "ip", default);
        f.Enrollment.ExamSchedule.EntryClosesAt = Now; await f.Db.SaveChangesAsync();
        Assert.Null(await Auth(f).ConfirmWebFaceAsync(match.Ticket, "ip", default));
        Assert.Null(await Auth(f).ConfirmFaceAsync(match.Ticket, "ip", default));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task WebBlocksActiveExamBeforeMatchOrBeforeConfirm(bool beforeMatch)
    {
        await using var f = new Fixture(); await f.SeedAsync(); EnableWeb(f);
        var match = beforeMatch ? null : await f.Service().MatchWebAsync(Frames, "ip", default);
        f.Db.Add(new ExamAttempt { EnrollmentId = f.Enrollment.EnrollmentId }); await f.Db.SaveChangesAsync();
        if (beforeMatch)
            Assert.Equal("FACE_NO_MATCH", (await Assert.ThrowsAsync<FaceSignInException>(() => f.Service().MatchWebAsync(Frames, "ip", default))).Code);
        else
            Assert.Null(await Auth(f).ConfirmWebFaceAsync(match!.Ticket, "ip", default));
    }

    [Fact]
    public async Task CorruptEmbeddingStopsExamButWebRepairsItAndContinues()
    {
        await using var f = new Fixture(); await f.SeedAsync(); EnableWeb(f);
        await using var other = new Fixture(f.Options, f.Protector); await other.SeedAsync();
        var broken = await other.Db.Set<FaceEmbedding>().SingleAsync(v => v.UserId == other.User.UserId);
        broken.EncryptedVector = "invalid-payload"; await other.Db.SaveChangesAsync();
        Assert.Equal("FACE_UNAVAILABLE", (await Assert.ThrowsAsync<FaceSignInException>(() => f.Service().MatchAsync(Frames, "ip", default))).Code);
        var match = await f.Service().MatchWebAsync(Frames, "ip", default);
        Assert.Equal(f.User.UserCode, match.UserCode);
        var repaired = await f.Db.Set<FaceEmbedding>().AsNoTracking().SingleAsync(v => v.UserId == other.User.UserId);
        Assert.Equal("Retry", repaired.Status); Assert.Null(repaired.EncryptedVector);
        Assert.Contains(await new LearnAble.BE.Repositories.Implementations.FaceEmbeddingRepository(f.Options)
            .PendingAsync(f.Settings.ModelVersion, 1, Now, default), w => w.UserId == other.User.UserId);
        Assert.True(await f.Db.Set<FaceSignInAttempt>().AnyAsync(a => a.Purpose == "Web" && a.Reason == "EmbeddingUnreadable" && a.UserId == other.User.UserId));
    }

    [Fact]
    public async Task RepairCannotInvalidateAReplacementVector()
    {
        await using var f = new Fixture(); await f.SeedAsync();
        var snapshot = Assert.Single(await f.Repository.CandidatesAsync(Now, 60, 1, f.Settings.ModelVersion, default, "Web"));
        var row = await f.Db.Set<FaceEmbedding>().SingleAsync();
        row.EncryptedVector = f.Protector.Protect(f.User.UserId, f.Photo.Revision, f.Consent.Revision, f.Settings.ModelVersion, Vector());
        await f.Db.SaveChangesAsync();
        Assert.False(await f.Repository.MarkCorruptAsync(snapshot, f.Settings.ModelVersion, Now, default));
        Assert.Equal("Ready", row.Status);
    }

    [Fact]
    public async Task ConfirmationUsesSingleAccountEligibilityInsteadOfLoadingCandidatePool()
    {
        await using var f = new Fixture(); await f.SeedAsync(); EnableWeb(f);
        var match = await f.Service().MatchWebAsync(Frames, "ip", default);
        var ticket = await f.Db.Set<FaceSignInTicket>().SingleAsync();
        var repository = new Mock<IFaceSignInRepository>(MockBehavior.Strict);
        repository.Setup(r => r.TicketAsync(It.IsAny<string>(), default)).ReturnsAsync(ticket);
        repository.Setup(r => r.BeginConfirmationAsync(default)).ReturnsAsync((IRepositoryTransaction?)null);
        repository.Setup(r => r.EligibleAsync(ticket, Now, 60, f.Settings.ModelVersion, default)).ReturnsAsync(true);
        repository.Setup(r => r.ConsumeTicketAsync(It.IsAny<string>(), Now, default)).ReturnsAsync(true);
        repository.Setup(r => r.LogAsync(It.IsAny<FaceSignInAttempt>(), default)).Returns(Task.CompletedTask);
        Assert.NotNull(await Auth(f, repository.Object).ConfirmWebFaceAsync(match.Ticket, "ip", default));
        repository.Verify(r => r.CandidatesAsync(It.IsAny<DateTimeOffset>(), It.IsAny<int>(), It.IsAny<int>(),
            It.IsAny<string>(), It.IsAny<CancellationToken>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task DisablingWebLeavesExamAvailable()
    {
        await using var f = new Fixture(); await f.SeedAsync();
        Assert.False(f.Service().WebAvailable); Assert.True(f.Service().Available);
        Assert.Equal("FACE_UNAVAILABLE", (await Assert.ThrowsAsync<FaceSignInException>(() => f.Service().MatchWebAsync(Frames, "ip", default))).Code);
        Assert.NotNull(await f.Service().MatchAsync(Frames, "ip", default));
    }

    [Theory]
    [InlineData(FaceLivenessResult.Failed, "FACE_NO_MATCH", "LivenessFailed")]
    [InlineData(FaceLivenessResult.NotClear, "FACE_NOT_CLEAR", "FaceNotClear")]
    [InlineData(FaceLivenessResult.Unavailable, "FACE_UNAVAILABLE", "LivenessUnavailable")]
    public async Task LivenessRefusalIsLoggedBeforeAnyCandidateOrIdentityLookup(FaceLivenessResult result, string code, string reason)
    {
        await using var f = new Fixture(); await f.SeedAsync(); EnableWeb(f);
        var repository = new Mock<IFaceSignInRepository>(MockBehavior.Strict);
        FaceSignInAttempt? audit = null;
        repository.Setup(r => r.LogAsync(It.IsAny<FaceSignInAttempt>(), default))
            .Callback<FaceSignInAttempt, CancellationToken>((a, _) => audit = a).Returns(Task.CompletedTask);
        var engine = new Mock<IFaceEmbeddingEngine>(); engine.SetupGet(e => e.Available).Returns(true);
        engine.SetupGet(e => e.ModelVersion).Returns(f.Settings.ModelVersion);
        engine.Setup(e => e.ExtractAsync(It.IsAny<byte[]>(), true, default)).ReturnsAsync(new FaceImageResult("Ok", Vector()));
        var live = new Mock<IFaceLivenessChecker>(); live.SetupGet(l => l.Available).Returns(true);
        live.As<IFaceLivenessDiagnostics>().Setup(l => l.AssessAsync(Frames, default))
            .ReturnsAsync(new FaceLivenessAssessment(result, .05, "test-pad-v1"));
        var pool = new Mock<IFaceInferencePool>(); pool.SetupGet(p => p.WebEmbedding).Returns(engine.Object);
        pool.SetupGet(p => p.WebLiveness).Returns(live.Object);
        var service = new FaceSignInService(repository.Object, engine.Object, live.Object, f.Protector, Options.Create(f.Settings),
            new EnvironmentInfo("Production"), new Actor(f.User.UserId, f.User.UniversityId!.Value), new Clock(), pool.Object);
        var refusal = await Assert.ThrowsAsync<FaceSignInException>(() => service.MatchWebAsync(Frames, "ip", default));
        Assert.Equal(code, refusal.Code); Assert.DoesNotContain(f.User.FullName, refusal.Message);
        Assert.NotNull(audit); Assert.Equal(reason, audit!.Reason); Assert.Equal("Web", audit.Purpose);
        Assert.Equal(.05, audit.LivenessScore); Assert.Equal("test-pad-v1", audit.LivenessModelVersion);
        Assert.Null(audit.UserId);
        repository.Verify(r => r.LogAsync(It.IsAny<FaceSignInAttempt>(), default), Times.Once);
        repository.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task WebAcceptsFiveFramesAndItsFullQueueDoesNotBlockExam()
    {
        using var factory = new AudioApiFactory();
        var occupied = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var service = new Mock<IFaceSignInService>();
        service.SetupGet(s => s.Available).Returns(true); service.SetupGet(s => s.WebAvailable).Returns(true);
        service.Setup(s => s.MatchWebAsync(It.IsAny<IReadOnlyList<byte[]>>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(async (IReadOnlyList<byte[]> frames, string ip, CancellationToken ct) =>
            {
                Assert.Equal(5, frames.Count); occupied.TrySetResult(); await release.Task.WaitAsync(ct);
                return new FaceMatchDto(new string('A', 64), Now.AddMinutes(1), "Student", "University", "S1");
            });
        service.Setup(s => s.MatchAsync(It.IsAny<IReadOnlyList<byte[]>>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FaceMatchDto(new string('B', 64), Now.AddMinutes(1), "Exam Student", "University", "S2"));
        using var app = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.RemoveAll<IFaceSignInService>(); services.AddSingleton(service.Object);
        }));
        using var client = app.CreateClient();
        async Task<HttpResponseMessage> Match(string route)
        {
            using var form = new MultipartFormDataContent();
            for (var i = 0; i < 5; i++) form.Add(new ByteArrayContent([1]), "frames", $"{i}.jpg");
            return await client.PostAsync(route, form);
        }
        var web = Enumerable.Range(0, 12).Select(_ => Match("/api/v1/auth/face/web/match")).ToArray();
        try
        {
            await occupied.Task.WaitAsync(TimeSpan.FromSeconds(30));
            using var rejected = await (await Task.WhenAny(web)).WaitAsync(TimeSpan.FromSeconds(30));
            Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
            using var exam = await Match("/api/v1/auth/face/match").WaitAsync(TimeSpan.FromSeconds(30));
            Assert.Equal(HttpStatusCode.OK, exam.StatusCode);
        }
        finally { release.TrySetResult(); }
        var responses = await Task.WhenAll(web);
        Assert.Equal(11, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        foreach (var response in responses) response.Dispose();
        var pool = app.Services.GetRequiredService<IFaceInferencePool>();
        Assert.NotSame(pool.WebEmbedding, app.Services.GetRequiredService<IFaceEmbeddingEngine>());
        Assert.NotSame(pool.WebEmbedding, pool.BackgroundEmbedding);
        Assert.NotSame(pool.WebLiveness, app.Services.GetRequiredService<IFaceLivenessChecker>());
    }

    [Fact]
    public async Task WebAuthRateLimitIsSeparateFromExam()
    {
        using var factory = new AudioApiFactory(); using var client = factory.CreateClient();
        for (var i = 0; i < 60; i++)
        {
            using var response = await client.PostAsJsonAsync("/api/v1/auth/face/web/confirm", new { ticket = new string('A', 64) });
            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        }
        using var limited = await client.PostAsJsonAsync("/api/v1/auth/face/web/confirm", new { ticket = new string('A', 64) });
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        using var exam = await client.PostAsJsonAsync("/api/v1/auth/face/confirm", new { ticket = new string('A', 64) });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, exam.StatusCode);
    }
}
