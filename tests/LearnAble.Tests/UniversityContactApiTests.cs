using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Tenancy;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Xunit;
namespace LearnAble.BE.Tests;
public sealed class UniversityContactApiTests
{
    private const string Public = "/api/v1/university-contact-requests";
    private const string Admin = "/api/v1/admin/university-contact-requests";
    private static object Form => new { universityName = "Example University", contactName = "Contact Person", contactEmail = "contact@example.edu", contactPhone = "+84 901234567", message = "Please contact our university." };
    private static async Task<AppUser> Actor(AudioApiFactory factory, UserRole role)
    {
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var actor = new AppUser { UniversityId = await db.Universities.Select(x => x.UniversityId).FirstAsync(), Role = role,
            Status = UserStatus.Active, UserCode = Guid.NewGuid().ToString("N")[..12], Email = $"{Guid.NewGuid():N}@example.com", FullName = "Contact test" };
        db.Add(actor); await db.SaveChangesAsync(); return actor;
    }
    private static void SignIn(HttpClient client, AppUser actor)
    {
        var jwt = new JwtService(Options.Create(new JwtSettings { Secret = AudioApiFactory.Secret, Issuer = "AudioTests", Audience = "AudioTests", AccessTokenExpiryMinutes = 60 }));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", jwt.GenerateAccessToken(actor.UserId, actor.FullName, actor.Email, actor.Role.ToString(), actor.UniversityId));
    }
    private static async Task<JsonElement> Data(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}: {body}");
        return JsonDocument.Parse(body).RootElement.GetProperty("data").Clone();
    }
    private static Task<HttpResponseMessage> Patch(HttpClient client, string path, string status, string? tag)
    {
        var request = new HttpRequestMessage(HttpMethod.Patch, path) { Content = JsonContent.Create(new { status, adminNote = "Internal follow-up" }) };
        if (tag is not null) { request.Headers.TryAddWithoutValidation("If-Match", tag); }
        return client.SendAsync(request);
    }
    [Fact]
    public async Task PublicReceiptAndAdminWorkflowSupportAllStatesWithConcurrencyAndAudit()
    {
        using var factory = new AudioApiFactory(); using var client = factory.CreateClient();
        var created = await client.PostAsJsonAsync(Public, Form);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var receipt = await Data(created); var id = receipt.GetProperty("requestId").GetGuid();
        Assert.False(receipt.TryGetProperty("contactEmail", out _));
        Assert.False(receipt.TryGetProperty("adminNote", out _));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(Admin)).StatusCode);
        SignIn(client, await Actor(factory, UserRole.Admin));
        var path = Admin + "/" + id;
        var detail = await client.GetAsync(path); await Data(detail);
        Assert.True(detail.Headers.CacheControl!.NoStore);
        var firstTag = detail.Headers.ETag!.ToString(); var tag = firstTag;
        Assert.Equal((HttpStatusCode)428, (await Patch(client, path, "InProgress", null)).StatusCode);
        foreach (var status in new[] { "InProgress", "Contacted", "Closed", "New" })
        {
            var response = await Patch(client, path, status, tag);
            Assert.Equal(status, (await Data(response)).GetProperty("status").GetString());
            tag = response.Headers.ETag!.ToString();
        }
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await Patch(client, path, "Closed", firstTag)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Patch(client, path, "Unknown", tag)).StatusCode);
        var list = await Data(await client.GetAsync(Admin + "?status=New&search=Example&pageSize=1"));
        Assert.Equal(1, list.GetProperty("totalCount").GetInt32());
        Assert.Equal(1, list.GetProperty("totalPages").GetInt32());
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var audits = await db.Set<AuditLog>().Where(x => x.EntityId == id).ToListAsync();
        Assert.Equal(4, audits.Count);
        Assert.All(audits, x => Assert.DoesNotContain("Internal follow-up", x.Changes));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(Admin + "/" + Guid.NewGuid())).StatusCode);
    }
    [Theory]
    [InlineData(UserRole.Student)] [InlineData(UserRole.Lecturer)] [InlineData(UserRole.Examiner)] [InlineData(UserRole.Staff)]
    public async Task UniversityAccountsCannotReadOrPatchRequests(UserRole role)
    {
        using var factory = new AudioApiFactory(); using var client = factory.CreateClient();
        var receipt = await Data(await client.PostAsJsonAsync(Public, Form)); var id = receipt.GetProperty("requestId").GetGuid();
        SignIn(client, await Actor(factory, role));
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(Admin)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(Admin + "/" + id)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Patch(client, Admin + "/" + id, "Closed", "anything")).StatusCode);
    }
    [Fact]
    public async Task FormValidationAndRateLimitAreEnforced()
    {
        using var factory = new AudioApiFactory(); using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(Public, new { universityName = " ", contactEmail = "bad" })).StatusCode);
        for (var i = 0; i < 4; i++) { Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync(Public, Form)).StatusCode); }
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostAsJsonAsync(Public, Form)).StatusCode);
    }
    private sealed class Scope(bool admin) : IUniversityContext
    {
        public Guid? UniversityId => Guid.NewGuid();
        public Guid? UserId => null;
        public bool IsSystemAdministrator => admin;
    }
    [Fact]
    public async Task PersistenceHidesContactsFromUniversityScopeAndRejectsTampering()
    {
        var options = new DbContextOptionsBuilder<LearnAbleDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        Guid id;
        await using (var offline = new LearnAbleDbContext(options))
        {
            var row = new UniversityContactRequest { UniversityName = "Original", CreatedAt = DateTimeOffset.UtcNow };
            offline.Add(row); await offline.SaveChangesAsync(); id = row.RequestId;
        }
        await using (var tenant = new LearnAbleDbContext(options, new Scope(false)))
        {
            Assert.Empty(await tenant.UniversityContactRequests.ToListAsync());
            var forged = new UniversityContactRequest { RequestId = id, Status = UniversityContactStatus.Closed };
            tenant.Update(forged);
            await Assert.ThrowsAsync<UniversityAccessException>(() => tenant.SaveChangesAsync());
        }
        await using (var admin = new LearnAbleDbContext(options, new Scope(true)))
        {
            var row = await admin.UniversityContactRequests.SingleAsync(); row.UniversityName = "Tampered";
            await Assert.ThrowsAsync<UniversityAccessException>(() => admin.SaveChangesAsync());
        }
    }
}
