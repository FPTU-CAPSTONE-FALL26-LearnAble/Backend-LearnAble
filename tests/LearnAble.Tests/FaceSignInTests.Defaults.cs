using System.Net;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class FaceSignInTests
{
    [Fact]
    public async Task MissingConsentBuildsEmbeddingSurvivesPurgeAndSignsIn()
    {
        await using var f = new Fixture(); await f.SeedAsync(withConsent: false, withEmbedding: false);
        Assert.True((await f.Service().GetStatusAsync(default)).Enabled);
        var worker = new FaceEmbeddingRepository(f.Options);
        var work = Assert.Single(await worker.PendingAsync(f.Settings.ModelVersion, 99, Now, default));
        Assert.Equal(Guid.Empty, work.ConsentRevision);
        var encrypted = f.Protector.Protect(work.UserId, work.PhotoRevision, work.ConsentRevision, f.Settings.ModelVersion, Vector());
        Assert.True(await worker.StoreAsync(work, f.Settings.ModelVersion, encrypted, Now, default));
        await worker.PurgeAsync(Now, 30, default);
        Assert.Equal("Ready", (await f.Service().GetStatusAsync(default)).PhotoStatus);
        Assert.Single(await f.Repository.CandidatesAsync(Now, 60, 99, f.Settings.ModelVersion, default));
        var ticket = await f.Service().MatchAsync(Frames, "ip", default);
        var users = new Mock<IAuthenticationRepository<AppUser>>(); users.Setup(x => x.GetByIdAsync(f.User.UserId)).ReturnsAsync(f.User);
        var refresh = new Mock<IRefreshTokenRepository>(); var jwt = new Mock<IJwtService>();
        jwt.Setup(x => x.GenerateRefreshToken()).Returns("test-refresh");
        var auth = new AuthService(users.Object, refresh.Object, jwt.Object, Options.Create(new JwtSettings()), time: new Clock(),
            faceRepository: f.Repository, faceService: f.Service(), faceSettings: Options.Create(f.Settings));
        Assert.NotNull(await auth.ConfirmFaceAsync(ticket.Ticket, "ip", default));
        refresh.Verify(x => x.AddAsync(It.IsAny<RefreshToken>()), Times.Once);
        Assert.Empty(f.Db.Set<FaceSignInConsent>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FirstPreferenceInvalidatesDefaultRevisionAndFencesInflightWorker(bool enabled)
    {
        await using var f = new Fixture(); await f.SeedAsync(withConsent: false);
        await f.Service().MatchAsync(Frames, "ip", default);
        var old = new FaceEmbeddingWork(f.User.UserId, f.User.UniversityId!.Value, f.Photo.Revision, Guid.Empty, "photos", "student.jpg");
        var status = await f.Service().SetConsentAsync(enabled, 999, default);
        Assert.Equal(enabled, status.Enabled);
        Assert.Empty(f.Db.Set<FaceEmbedding>()); Assert.Empty(f.Db.Set<FaceSignInTicket>());
        var worker = new FaceEmbeddingRepository(f.Options);
        Assert.False(await worker.StoreAsync(old, f.Settings.ModelVersion, "obsolete", Now, default));
        var pending = await worker.PendingAsync(f.Settings.ModelVersion, 1, Now, default);
        if (enabled)
            Assert.Equal((await f.Db.Set<FaceSignInConsent>().SingleAsync()).Revision, Assert.Single(pending).ConsentRevision);
        else
            Assert.Empty(pending);
    }

    [Fact]
    public async Task ExistingEncryptedEmbeddingAndConsentRemainUsableAfterPolicyVersionChanges()
    {
        await using var f = new Fixture(); await f.SeedAsync();
        f.Settings.PolicyVersion = 2;
        var before = await f.Db.Set<FaceEmbedding>().AsNoTracking().SingleAsync();
        var worker = new FaceEmbeddingRepository(f.Options);
        await worker.PurgeAsync(Now, 30, default);
        Assert.Empty(await worker.PendingAsync(f.Settings.ModelVersion, 2, Now, default));
        Assert.Equal("Ready", (await f.Service().GetStatusAsync(default)).PhotoStatus);
        Assert.NotNull(await f.Service().MatchAsync(Frames, "ip", default));
        var after = await f.Db.Set<FaceEmbedding>().AsNoTracking().SingleAsync();
        Assert.Equal(before.ConsentRevision, after.ConsentRevision);
        Assert.Equal(before.EncryptedVector, after.EncryptedVector);
    }

    [Fact]
    public async Task PhotoReplacementWithoutConsentInvalidatesOldEmbeddingAndQueuesNewRevision()
    {
        await using var f = new Fixture(); await f.SeedAsync(withConsent: false);
        await f.Service().MatchAsync(Frames, "ip", default);
        var old = new FaceEmbeddingWork(f.User.UserId, f.User.UniversityId!.Value, f.Photo.Revision, Guid.Empty, "photos", "student.jpg");
        f.Photo.Revision = Guid.NewGuid(); await f.Db.SaveChangesAsync();
        Assert.Empty(f.Db.Set<FaceEmbedding>()); Assert.Empty(f.Db.Set<FaceSignInTicket>());
        var worker = new FaceEmbeddingRepository(f.Options);
        Assert.False(await worker.StoreAsync(old, f.Settings.ModelVersion, "old", Now, default));
        var work = Assert.Single(await worker.PendingAsync(f.Settings.ModelVersion, 1, Now, default));
        Assert.Equal(f.Photo.Revision, work.PhotoRevision); Assert.Equal(Guid.Empty, work.ConsentRevision);
    }

    private static AppUser PhotoUser(Guid university, DateTimeOffset updated) => new()
    {
        UniversityId = university, Role = UserRole.Student, UserCode = Guid.NewGuid().ToString("N"),
        Email = Guid.NewGuid().ToString("N") + "@example.invalid",
        Photo = new UserPhoto
        {
            UpdatedAt = updated,
            Upload = new AccountImportPhoto { UniversityId = university, Status = "Attached", Bucket = "photos", ObjectKey = "photo.jpg" }
        }
    };

    [Fact]
    public async Task TwentyDueRetriesCannotDisplaceUnprocessedPhotos()
    {
        await using var f = new Fixture(); await f.SeedAsync(withConsent: false, withEmbedding: false);
        for (var i = 0; i < 20; i++)
        {
            var user = PhotoUser(f.User.UniversityId!.Value, Now.AddDays(-1));
            f.Db.Add(user);
            f.Db.Add(new FaceEmbedding
            {
                UserId = user.UserId, UniversityId = f.User.UniversityId.Value, PhotoRevision = user.Photo!.Revision,
                ConsentRevision = Guid.Empty, ModelVersion = f.Settings.ModelVersion, Status = "Retry", UpdatedAt = Now.AddMinutes(-2)
            });
        }
        for (var i = 0; i < 19; i++) f.Db.Add(PhotoUser(f.User.UniversityId!.Value, Now));
        await f.Db.SaveChangesAsync();
        var worker = new FaceEmbeddingRepository(f.Options);
        var batch = await worker.PendingAsync(f.Settings.ModelVersion, 1, Now, default);
        Assert.Equal(20, batch.Count);
        var retryIds = await f.Db.Set<FaceEmbedding>().Select(x => x.UserId).ToListAsync();
        Assert.DoesNotContain(batch, work => retryIds.Contains(work.UserId));
    }

    [Fact]
    public async Task ProcessorReportsFullBatchThenDrainsRemainingPhotosWithoutConsent()
    {
        await using var f = new Fixture(); await f.SeedAsync(withConsent: false, withEmbedding: false);
        for (var i = 0; i < 20; i++) f.Db.Add(PhotoUser(f.User.UniversityId!.Value, Now));
        await f.Db.SaveChangesAsync();
        var engine = new Mock<IFaceEmbeddingEngine>();
        engine.SetupGet(x => x.Available).Returns(true); engine.SetupGet(x => x.ModelVersion).Returns(f.Settings.ModelVersion);
        engine.Setup(x => x.ExtractAsync(It.IsAny<byte[]>(), false, default)).ReturnsAsync(new FaceImageResult("NoFace", null));
        var storage = new Mock<IUserPhotoStorage>();
        storage.Setup(x => x.ReadPhotoAsync(It.IsAny<string>(), It.IsAny<string>(), default)).ReturnsAsync(() => new byte[] { 1 });
        var processor = new FaceEmbeddingProcessor(new FaceEmbeddingRepository(f.Options), storage.Object, engine.Object, f.Protector,
            Options.Create(f.Settings), new Clock(), NullLogger<FaceEmbeddingProcessor>.Instance);
        Assert.Equal(20, await processor.RunAsync(default));
        Assert.Equal(1, await processor.RunAsync(default));
        Assert.Equal(0, await processor.RunAsync(default));
        Assert.Equal(21, await f.Db.Set<FaceEmbedding>().CountAsync());
    }

    [Fact]
    public async Task TenConcurrentMatchRequestsWaitInQueueAndComplete()
    {
        using var factory = new AudioApiFactory();
        var entered = 0;
        var occupied = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var service = new Mock<IFaceSignInService>(); service.SetupGet(x => x.Available).Returns(true);
        service.Setup(x => x.MatchAsync(It.IsAny<IReadOnlyList<byte[]>>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(async (IReadOnlyList<byte[]> frames, string ip, CancellationToken ct) =>
            {
                if (Interlocked.Increment(ref entered) == 2) occupied.TrySetResult();
                await release.Task.WaitAsync(ct);
                return new FaceMatchDto(new string('A', 64), Now.AddMinutes(1), "Student", "University");
            });
        using var app = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.RemoveAll<IFaceSignInService>(); services.AddSingleton(service.Object);
        }));
        using var client = app.CreateClient();
        async Task<HttpResponseMessage> Match()
        {
            using var form = new MultipartFormDataContent();
            for (var i = 0; i < 3; i++) form.Add(new ByteArrayContent([1]), "frames", $"{i}.jpg");
            return await client.PostAsync("/api/v1/auth/face/match", form);
        }
        var requests = Enumerable.Range(0, 10).Select(_ => Match()).ToArray();
        try
        {
            await occupied.Task.WaitAsync(TimeSpan.FromSeconds(30));
            Assert.Equal(2, Volatile.Read(ref entered));
        }
        finally { release.TrySetResult(); }
        foreach (var response in await Task.WhenAll(requests))
        {
            using (response) Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
        Assert.Equal(10, entered);
    }
}
