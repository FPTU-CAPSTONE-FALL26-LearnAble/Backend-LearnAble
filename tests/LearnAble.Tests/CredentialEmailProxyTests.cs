using System.Net;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class CredentialEmailProxyTests
{
    [Theory]
    [InlineData("127.0.0.1", true, "127.0.0.1", "forgot-password", 202)]
    [InlineData("203.0.113.10", false, "127.0.0.1", "forgot-password", 202)]
    [InlineData("127.0.0.1", false, "", "forgot-password", 202)]
    [InlineData("127.0.0.1", true, "127.0.0.1", "login", 401)]
    [InlineData("203.0.113.10", false, "127.0.0.1", "login", 401)]
    [InlineData("127.0.0.1", false, "", "login", 401)]
    public async Task OnlyTrustedProxyCanSupplyClientIpForAuthRateLimits(string peer, bool trusted, string configuredProxy, string route, int allowedStatus)
    {
        using var factory = new AudioApiFactory();
        using var app = factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?> { ["ReverseProxy:KnownProxies:0"] = configuredProxy })));
        using var client = app.CreateClient();
        var body = Encoding.UTF8.GetBytes("{\"email\":\"unknown@example.invalid\",\"identifier\":\"unknown@example.invalid\",\"password\":\"fixture-password\"}");
        var count = route == "login" ? 6 : 31;
        for (var i = 0; i < count; i++)
        {
            var response = await app.Server.SendAsync(context =>
            {
                context.Connection.RemoteIpAddress = IPAddress.Parse(peer);
                context.Request.Method = "POST"; context.Request.Path = "/api/v1/auth/" + route;
                context.Request.ContentType = "application/json"; context.Request.ContentLength = body.Length;
                context.Request.Body = new MemoryStream(body);
                context.Request.Headers["X-Forwarded-For"] = $"198.51.100.{i + 1}";
            });
            Assert.Equal(!trusted && i == count - 1 ? 429 : allowedStatus, response.Response.StatusCode);
        }
    }
}
