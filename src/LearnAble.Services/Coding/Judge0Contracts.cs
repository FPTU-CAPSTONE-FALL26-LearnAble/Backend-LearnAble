namespace LearnAble.BE.Services.Coding;

public sealed record Judge0Language(int Id, string Name);

public sealed record Judge0Execution(
    int LanguageId,
    string SourceCode,
    string Input,
    decimal CpuSeconds,
    decimal WallSeconds,
    int MemoryKb);

public enum Judge0Status
{
    InQueue = 1,
    Processing = 2,
    Executed = 3,
    WrongAnswer = 4,
    TimeLimitExceeded = 5,
    CompilationError = 6,
    RuntimeError = 7,
    InternalError = 13,
    ExecutionFormatError = 14
}

public sealed record Judge0Output(byte[]? Stdout, byte[]? Stderr, byte[]? CompilationOutput);

public enum Judge0Failure
{
    Disabled,
    Authentication,
    QueueFull,
    InvalidPayload,
    Unavailable,
    InvalidResponse,
    DispatchUncertain
}

public sealed class Judge0Exception(Judge0Failure failure, TimeSpan? retryAfter = null)
    : Exception($"Judge0 request failed ({failure}).")
{
    public Judge0Failure Failure { get; } = failure;
    public TimeSpan? RetryAfter { get; } = retryAfter;
}
