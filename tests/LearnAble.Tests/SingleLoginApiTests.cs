using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using LearnAble.BE.Repositories.Enums;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class SingleLoginApiTests
{
    [Fact]
    public async Task NewLoginRejectsOldAccessAndRefreshTokensThroughApi()
    {
        using var factory = new AudioApiFactory();
        using var fixtures = new StaffManagementApiTests(factory);
        var user = await fixtures.User(UserRole.Student);
        using var client = factory.CreateClient();
        async Task<(string Access, string Refresh)> Login()
        {
            using var response = await client.PostAsJsonAsync("/api/v1/auth/login", new
            { identifier = user.UserCode, password = StaffManagementApiTests.Password });
            Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
            var data = await StaffManagementApiTests.Data(response);
            return (data.GetProperty("accessToken").GetString()!, data.GetProperty("refreshToken").GetString()!);
        }
        async Task<HttpStatusCode> Me(string access)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/me");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", access);
            using var response = await client.SendAsync(request);
            return response.StatusCode;
        }
        var first = await Login();
        Assert.Equal(HttpStatusCode.OK, await Me(first.Access));
        var second = await Login();
        Assert.Equal(HttpStatusCode.Unauthorized, await Me(first.Access));
        Assert.Equal(HttpStatusCode.OK, await Me(second.Access));
        using var oldRefresh = await client.PostAsJsonAsync("/api/v1/auth/refresh-token", new { refreshToken = first.Refresh });
        Assert.Equal(HttpStatusCode.Unauthorized, oldRefresh.StatusCode);
        using var refreshed = await client.PostAsJsonAsync("/api/v1/auth/refresh-token", new { refreshToken = second.Refresh });
        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
        Assert.Equal(HttpStatusCode.OK, await Me(second.Access));
    }
}
