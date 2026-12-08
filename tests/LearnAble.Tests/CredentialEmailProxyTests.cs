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
        async Task<int> SendAsync(int i)
        {
            var response = await app.Server.SendAsync(context =>
            {
                context.Connection.RemoteIpAddress = IPAddress.Parse(peer);
                context.Request.Method = "POST"; context.Request.Path = "/api/v1/auth/" + route;
                context.Request.ContentType = "application/json"; context.Request.ContentLength = body.Length;
                context.Request.Body = new MemoryStream(body);
                context.Request.Headers["X-Forwarded-For"] = $"198.51.100.{i + 1}";
            });
            return response.Response.StatusCode;
        }

        if (route == "forgot-password")
        {
            // Start all requests in one rate-limit window. Sequential email handling can exceed a minute.
            var statuses = await Task.WhenAll(Enumerable.Range(0, 31).Select(SendAsync));
            Assert.Equal(trusted ? 0 : 1, statuses.Count(status => status == 429));
            Assert.Equal(trusted ? 31 : 30, statuses.Count(status => status == allowedStatus));
        }
        else
        {
            for (var i = 0; i < 6; i++)
            {
                Assert.Equal(!trusted && i == 5 ? 429 : allowedStatus, await SendAsync(i));
            }
        }
    }
}
