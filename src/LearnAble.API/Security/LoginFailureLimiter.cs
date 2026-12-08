using Microsoft.Extensions.Caching.Memory;

namespace LearnAble.BE.API.Security;

public sealed class LoginFailureLimiter(IMemoryCache cache)
{
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(5);
    private readonly SemaphoreSlim[] _locks = Enumerable.Range(0, 128).Select(_ => new SemaphoreSlim(1, 1)).ToArray();

    public async Task<bool?> ExecuteAsync(string ip, Func<Task<bool>> authenticate, CancellationToken cancellationToken)
    {
        var gate = _locks[(int)((uint)StringComparer.Ordinal.GetHashCode(ip) % (uint)_locks.Length)];
        await gate.WaitAsync(cancellationToken);
        try
        {
            var key = "login-failures:" + ip;
            var now = DateTimeOffset.UtcNow;
            var failures = cache.Get<List<DateTimeOffset>>(key) ?? [];
            failures.RemoveAll(time => now - time >= Window);
            if (failures.Count >= 5)
                return null;

            var succeeded = await authenticate();
            if (!succeeded)
            {
                failures.Add(DateTimeOffset.UtcNow);
                cache.Set(key, failures, Window);
            }
            return succeeded;
        }
        finally { gate.Release(); }
    }
}
