namespace LearnAble.BE.Services.Implementations;

/// <summary>Process-local dependency protection. Shared provider quotas also need deployment controls.</summary>
public sealed class AssistantProviderCircuit
{
    private readonly object _sync = new();
    private int _failures;
    private DateTimeOffset _retryAt;
    public bool IsOpen { get { lock (_sync) { return _retryAt > DateTimeOffset.UtcNow; } } }
    public void Success() { lock (_sync) { _failures = 0; _retryAt = default; } }
    public void Failure()
    {
        lock (_sync)
        {
            if (++_failures >= 3) _retryAt = DateTimeOffset.UtcNow.AddSeconds(30);
        }
    }
}
