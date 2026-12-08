using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class AssistantRateLimitTests(AudioApiFactory factory) : IClassFixture<AudioApiFactory>
{
    [Fact]
    public async Task Assistant_allows_1000_requests_per_window_and_keeps_accounts_isolated()
    {
        var limiter = factory.Services.GetRequiredService<IOptions<RateLimiterOptions>>().Value.GlobalLimiter!;
        static DefaultHttpContext Actor()
        {
            var context = new DefaultHttpContext();
            context.Request.Path = "/api/v1/me/learning-assistant/conversations";
            context.User = new ClaimsPrincipal(new ClaimsIdentity(new[]
            { new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()) }, "test"));
            return context;
        }
        var actor = Actor();
        for (var i = 0; i < 1000; i++)
        {
            using var lease = await limiter.AcquireAsync(actor);
            Assert.True(lease.IsAcquired);
        }
        using var rejected = await limiter.AcquireAsync(actor);
        Assert.False(rejected.IsAcquired);
        using var other = await limiter.AcquireAsync(Actor());
        Assert.True(other.IsAcquired);
    }
}
