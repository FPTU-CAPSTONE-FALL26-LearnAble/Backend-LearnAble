using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Monitoring;

// One fixed bucket per second: bounded memory regardless of request volume.
public sealed class RequestMetrics(TimeProvider clock)
{
    private const int WindowSeconds = 300;
    private readonly object _gate = new();
    private readonly Bucket[] _buckets = new Bucket[WindowSeconds];
    private readonly DateTimeOffset _startedAt = clock.GetUtcNow();

    public double UptimeSeconds => Math.Max(0, (clock.GetUtcNow() - _startedAt).TotalSeconds);

    public void Record(int statusCode, double durationMs)
    {
        var second = clock.GetUtcNow().ToUnixTimeSeconds();
        lock (_gate)
        {
            var index = (int)(second % WindowSeconds);
            var bucket = _buckets[index];
            if (bucket.Second != second)
            {
                bucket = new Bucket { Second = second };
            }
            bucket.Requests++;
            bucket.Errors += statusCode >= 500 ? 1 : 0;
            bucket.DurationMs += Math.Max(0, durationMs);
            _buckets[index] = bucket;
        }
    }

    public RequestMetricsDto Snapshot()
    {
        var now = clock.GetUtcNow().ToUnixTimeSeconds();
        lock (_gate)
        {
            long requests = 0, errors = 0;
            double duration = 0;
            foreach (var bucket in _buckets)
            {
                if (bucket.Second > now - WindowSeconds && bucket.Second <= now)
                {
                    requests += bucket.Requests;
                    errors += bucket.Errors;
                    duration += bucket.DurationMs;
                }
            }
            return new(WindowSeconds, requests, errors, requests == 0 ? 0 : errors * 100.0 / requests,
                requests == 0 ? 0 : duration / requests);
        }
    }

    private struct Bucket
    {
        public long Second;
        public long Requests;
        public long Errors;
        public double DurationMs;
    }
}
