using LearnAble.BE.API.Security;
using Microsoft.Extensions.Caching.Memory;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class LoginFailureLimiterTests
{
    [Fact]
    public async Task CountsOnlyFailuresAndBlocksTheSixthAttemptPerIp()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var limiter = new LoginFailureLimiter(cache);
        for (var i = 0; i < 10; i++)
            Assert.True(await limiter.ExecuteAsync("client-a", () => Task.FromResult(true), default));
        for (var i = 0; i < 5; i++)
            Assert.False(await limiter.ExecuteAsync("client-a", () => Task.FromResult(false), default));
        Assert.Null(await limiter.ExecuteAsync("client-a", () => Task.FromResult(true), default));
        Assert.True(await limiter.ExecuteAsync("client-b", () => Task.FromResult(true), default));
    }

    [Fact]
    public async Task ConcurrentFailuresCannotBypassTheLimit()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var limiter = new LoginFailureLimiter(cache);
        var results = await Task.WhenAll(Enumerable.Range(0, 10)
            .Select(_ => limiter.ExecuteAsync("client", () => Task.FromResult(false), default)));
        Assert.Equal(5, results.Count(result => result == false));
        Assert.Equal(5, results.Count(result => result is null));
    }
}
