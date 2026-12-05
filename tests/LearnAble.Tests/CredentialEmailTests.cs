using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class CredentialEmailTests : IDisposable
{
    private readonly AudioApiFactory factory;
    private readonly HttpClient client;
    private const string Original = "OriginalPassword123";
    public CredentialEmailTests() : this(null) { }
    internal CredentialEmailTests(DbContextOptions<LearnAbleDbContext>? options)
    {
        factory = options is null ? new AudioApiFactory() : new AudioApiFactory(options);
        client = factory.CreateClient();
    }
    private IEmailPayloadProtector Protector => factory.Services.GetRequiredService<IEmailPayloadProtector>();
    private async Task<AppUser> User()
    {
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var user = new AppUser { UniversityId = await db.Universities.Where(x => x.Status == UniversityStatus.Active).Select(x => x.UniversityId).FirstAsync(),
            Email = $"{Guid.NewGuid():N}@example.invalid", UserCode = Guid.NewGuid().ToString("N")[..16], FullName = "Email recipient",
            Role = UserRole.Student, PasswordHash = BCrypt.Net.BCrypt.HashPassword(Original), Revision = Guid.NewGuid() };
        db.Add(user); await db.SaveChangesAsync(); return user;
    }
    private async Task<(CredentialEmail Email, string Secret)> Mail(Guid id, string kind)
    {
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var mail = await db.Set<CredentialEmail>().Where(x => x.UserId == id && x.Kind == kind).OrderByDescending(x => x.CreatedAt).FirstAsync();
        return (mail, JsonSerializer.Deserialize<CredentialEmailPayload>(Protector.Unprotect(mail.Id, mail.EncryptedPayload!))!.Secret);
    }
    private Task<HttpResponseMessage> Post(string route, object body) => client.PostAsJsonAsync("/api/v1/auth/" + route, body);
    private static async Task<JsonElement> Data(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
    }

    [Fact]
    public async Task RecoveryEmailsAPermanentEightCharacterPasswordAndRevokesSessionsImmediately()
    {
        var user = await User();
        var login = await Data(await Post("login", new { identifier = user.Email, password = Original }));
        var oldAccess = login.GetProperty("accessToken").GetString();
        var oldRefresh = login.GetProperty("refreshToken").GetString();
        var known = await Post("forgot-password", new { email = user.Email });
        var unknown = await Post("forgot-password", new { email = "unknown@example.invalid" });
        Assert.Equal(HttpStatusCode.Accepted, known.StatusCode);
        Assert.Equal(await known.Content.ReadAsStringAsync(), await unknown.Content.ReadAsStringAsync());
        var password = await Mail(user.UserId, "PasswordRecovery");
        Assert.Equal(8, password.Secret.Length);
        Assert.DoesNotContain(password.Secret, await known.Content.ReadAsStringAsync());
        Assert.DoesNotContain(password.Secret, password.Email.EncryptedPayload!);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Post("login", new { identifier = user.Email, password = Original })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Post("refresh-token", new { refreshToken = oldRefresh })).StatusCode);
        var me = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/me"); me.Headers.Authorization = new("Bearer", oldAccess);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(me)).StatusCode);
        var next = await Data(await Post("login", new { identifier = user.Email, password = password.Secret }));
        Assert.False(next.GetProperty("mustChangePassword").GetBoolean());
        await using var verify = new LearnAbleDbContext(factory.DatabaseOptions);
        var stored = (await verify.AppUsers.FindAsync(user.UserId))!;
        Assert.False(stored.MustChangePassword); Assert.Equal(1, stored.SecurityVersion);
        Assert.True(BCrypt.Net.BCrypt.Verify(password.Secret, stored.PasswordHash));
        Assert.Equal(1, await verify.Set<CredentialEmail>().CountAsync(x => x.UserId == user.UserId));
        Assert.True(await verify.AuditLogs.AnyAsync(x => x.EntityId == user.UserId && x.Action == "PasswordRecovery"));
        // The retired confirmation step must not change the generated password.
        var retired = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/reset-password")
        { Content = JsonContent.Create(new { email = user.Email, code = password.Secret }) };
        retired.Headers.Authorization = new("Bearer", next.GetProperty("accessToken").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await client.SendAsync(retired)).StatusCode);
    }

    [Fact]
    public async Task CooldownDoesNotReplaceThePasswordOrQueueDuplicateEmails()
    {
        var user = await User();
        await Post("forgot-password", new { email = user.Email });
        var first = await Mail(user.UserId, "PasswordRecovery");
        Assert.Equal(HttpStatusCode.Accepted, (await Post("forgot-password", new { email = user.Email })).StatusCode);
        await using var verify = new LearnAbleDbContext(factory.DatabaseOptions);
        Assert.Equal(1, await verify.Set<CredentialEmail>().CountAsync(x => x.UserId == user.UserId));
        var stored = (await verify.AppUsers.FindAsync(user.UserId))!;
        Assert.Equal(1, stored.SecurityVersion); Assert.True(BCrypt.Net.BCrypt.Verify(first.Secret, stored.PasswordHash));
    }

    [Fact]
    public async Task HourlyLimitPersistsAfterEmailPayloadsAreDeleted()
    {
        var user = await User(); var clock = new Clock();
        for (var i = 0; i < 6; i++)
        {
            await using var repo = new CredentialMailRepository(factory.DatabaseOptions);
            var service = new PasswordRecoveryService(repo, new CredentialEmailService(Protector, clock), clock);
            await service.RequestAsync(user.Email, default); clock.Now = clock.Now.AddMinutes(2);
        }
        await using (var verify = new LearnAbleDbContext(factory.DatabaseOptions))
        {
            Assert.Equal(5, await verify.Set<CredentialEmail>().CountAsync(x => x.UserId == user.UserId));
            Assert.Equal(5, (await verify.AppUsers.FindAsync(user.UserId))!.SecurityVersion);
            foreach (var row in await verify.Set<CredentialEmail>().Where(x => x.UserId == user.UserId).ToListAsync())
            { row.EncryptedPayload = null; row.Status = "Sent"; }
            await verify.SaveChangesAsync();
        }
        clock.Now = clock.Now.AddHours(1);
        await using var last = new CredentialMailRepository(factory.DatabaseOptions);
        await new PasswordRecoveryService(last, new CredentialEmailService(Protector, clock), clock).RequestAsync(user.Email, default);
        await using var after = new LearnAbleDbContext(factory.DatabaseOptions);
        Assert.Equal(6, (await after.AppUsers.FindAsync(user.UserId))!.SecurityVersion);
    }

    [Fact]
    public async Task ExpiringEmailPayloadDoesNotExpireTheSignInPassword()
    {
        var user = await User();
        await Post("forgot-password", new { email = user.Email });
        var password = await Mail(user.UserId, "PasswordRecovery");
        await using (var db = new LearnAbleDbContext(factory.DatabaseOptions))
        { (await db.Set<CredentialEmail>().FindAsync(password.Email.Id))!.ExpiresAt = DateTimeOffset.UtcNow.AddSeconds(-1); await db.SaveChangesAsync(); }
        await using (var repo = new CredentialMailRepository(factory.DatabaseOptions)) { await repo.PurgeAsync(DateTimeOffset.UtcNow, default); }
        var next = await Data(await Post("login", new { identifier = user.Email, password = password.Secret }));
        Assert.False(next.GetProperty("mustChangePassword").GetBoolean());
    }

    [Fact]
    public async Task InactiveAccountsAreNotResetAndResponseRemainsGeneric()
    {
        var user = await User();
        await using (var db = new LearnAbleDbContext(factory.DatabaseOptions))
        { (await db.AppUsers.FindAsync(user.UserId))!.Status = UserStatus.Inactive; await db.SaveChangesAsync(); }
        var response = await Post("forgot-password", new { email = user.Email });
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        await using var verify = new LearnAbleDbContext(factory.DatabaseOptions);
        Assert.Equal(0, (await verify.AppUsers.FindAsync(user.UserId))!.SecurityVersion);
        Assert.False(await verify.Set<CredentialEmail>().AnyAsync(x => x.UserId == user.UserId));
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }
    private sealed class Sender : ICredentialEmailSender
    {
        public int Calls;
        public bool Fail;
        public string? Text;
        public Task<string> SendAsync(string recipient, LearnAble.BE.Services.DTOs.CredentialEmailContent content, CancellationToken ct)
        { Calls++; Text = content.Text; if (Fail) { throw new InvalidOperationException("fake delivery failure"); } return Task.FromResult("ses-message"); }
    }

    [Fact]
    public async Task DeliveryRetriesSameCredentialAndDeletesEncryptedPayloadAfterSuccess()
    {
        var user = await User(); var clock = new Clock();
        var emailService = new CredentialEmailService(Protector, clock);
        var queued = emailService.Create(user, "AbCd1234", "AccountCreated");
        await using (var db = new LearnAbleDbContext(factory.DatabaseOptions)) { db.Add(queued); await db.SaveChangesAsync(); }
        var sender = new Sender { Fail = true };
        await using var repo = new CredentialMailRepository(factory.DatabaseOptions);
        var processor = new CredentialEmailProcessor(repo, Protector, sender, Options.Create(new CredentialEmailSettings { Enabled = true }), clock, NullLogger<CredentialEmailProcessor>.Instance);
        Assert.True(await processor.ProcessAsync(default));
        Assert.False(await processor.ProcessAsync(default));
        sender.Fail = false; clock.Now = clock.Now.AddMinutes(1);
        Assert.True(await processor.ProcessAsync(default));
        Assert.Contains("AbCd1234", sender.Text!); Assert.Equal(2, sender.Calls);
        await using var verify = new LearnAbleDbContext(factory.DatabaseOptions);
        var saved = await verify.Set<CredentialEmail>().FindAsync(queued.Id);
        Assert.Equal("Sent", saved!.Status); Assert.Null(saved.EncryptedPayload); Assert.Equal("ses-message", saved.ProviderMessageId);
    }

    [Fact]
    public async Task StaleCredentialsAreCancelledInsteadOfSent()
    {
        var user = await User(); var clock = new Clock();
        var queued = new CredentialEmailService(Protector, clock).Create(user, "AbCd1234", "AccountCreated");
        await using (var db = new LearnAbleDbContext(factory.DatabaseOptions))
        { db.Add(queued); (await db.AppUsers.FindAsync(user.UserId))!.SecurityVersion++; await db.SaveChangesAsync(); }
        var sender = new Sender();
        await using var repo = new CredentialMailRepository(factory.DatabaseOptions);
        var processor = new CredentialEmailProcessor(repo, Protector, sender, Options.Create(new CredentialEmailSettings { Enabled = true }), clock, NullLogger<CredentialEmailProcessor>.Instance);
        Assert.True(await processor.ProcessAsync(default)); Assert.Equal(0, sender.Calls);
        await using var verify = new LearnAbleDbContext(factory.DatabaseOptions);
        var saved = await verify.Set<CredentialEmail>().FindAsync(queued.Id);
        Assert.Equal("Cancelled", saved!.Status); Assert.Null(saved.EncryptedPayload);
    }
    public void Dispose() { client.Dispose(); factory.Dispose(); }
}
