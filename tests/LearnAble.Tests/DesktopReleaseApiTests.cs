using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class DesktopReleaseApiTests
{
    [Fact]
    public async Task AdminUploadsAndPublishesWhileVisitorsCanCheckAndDownload()
    {
        using var baseFactory = new AudioApiFactory();
        var storage = new Mock<IDesktopReleaseStorage>();
        storage.Setup(x => x.GetReadUrlAsync(It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>())).ReturnsAsync("https://example.invalid/installer.zip");
        using var app = baseFactory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?> { ["DesktopReleases:Bucket"] = "test-bucket" }));
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IDesktopReleaseStorage>();
                services.AddSingleton(storage.Object);
            });
        });
        using var adminClient = app.CreateClient();
        using var visitor = app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        AppUser admin;
        await using (var db = new LearnAbleDbContext(baseFactory.DatabaseOptions))
        {
            admin = new AppUser
            {
                UniversityId = await db.Universities.Select(x => x.UniversityId).FirstAsync(),
                Role = UserRole.Admin, UserCode = Guid.NewGuid().ToString("N"),
                Email = $"{Guid.NewGuid():N}@example.com", FullName = "Release admin"
            };
            db.AppUsers.Add(admin);
            await db.SaveChangesAsync();
        }
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", StaffManagementApiTests.Token(admin));
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent("Windows"), "Platform");
        form.Add(new StringContent("1.2.3"), "Version");
        form.Add(new StringContent("false"), "IsRequired");
        form.Add(new ByteArrayContent([1, 2, 3]), "File", "LearnAble.zip");
        using var uploaded = await adminClient.PostAsync("/api/v1/admin/desktop-releases", form);
        Assert.Equal(HttpStatusCode.Created, uploaded.StatusCode);
        var release = await StaffManagementApiTests.Data(uploaded);
        var id = release.GetProperty("id").GetGuid();
        Assert.False(release.GetProperty("isPublished").GetBoolean());
        using var published = await adminClient.PostAsync($"/api/v1/admin/desktop-releases/{id}/publish", null);
        Assert.Equal(HttpStatusCode.OK, published.StatusCode);
        using var latest = await visitor.GetAsync("/api/v1/desktop-releases/latest?platform=Windows");
        Assert.Equal(HttpStatusCode.OK, latest.StatusCode);
        using var check = await visitor.GetAsync("/api/v1/desktop-releases/check?platform=Windows&version=1.0.0");
        Assert.Equal(HttpStatusCode.OK, check.StatusCode);
        using var download = await visitor.GetAsync($"/api/v1/desktop-releases/{id}/download");
        Assert.Equal(HttpStatusCode.Redirect, download.StatusCode);
        Assert.Equal("https://example.invalid/installer.zip", download.Headers.Location?.ToString());
        for (var requestNumber = 2; requestNumber <= 120; requestNumber++)
        {
            using var allowed = await visitor.GetAsync($"/api/v1/desktop-releases/{id}/download");
            Assert.Equal(HttpStatusCode.Redirect, allowed.StatusCode);
        }
        using var limited = await visitor.GetAsync($"/api/v1/desktop-releases/{id}/download");
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.Contains("Desktop download rate limit reached", await limited.Content.ReadAsStringAsync());
        using var latestAfterLimit = await visitor.GetAsync("/api/v1/desktop-releases/latest?platform=Windows");
        Assert.Equal(HttpStatusCode.OK, latestAfterLimit.StatusCode);
    }
}
