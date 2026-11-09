namespace LearnAble.BE.Services.Exceptions;

public enum TtsFailure
{
    /// <summary>Service unreachable or not ready (503). Retry later without counting an attempt.</summary>
    Unavailable,

    /// <summary>401/403: wrong or missing API key. Configuration error; retry later without counting an attempt.</summary>
    Unauthorized,

    /// <summary>400/422: the text or voice can never be synthesized as sent.</summary>
    InvalidInput,

    /// <summary>The request exceeded the configured timeout.</summary>
    Timeout,

    /// <summary>500 or an unusable response.</summary>
    ServerError
}

public sealed class TtsException : Exception
{
    public TtsException(TtsFailure failure, string message, Exception? inner = null) : base(message, inner)
    {
        Failure = failure;
    }

    public TtsFailure Failure { get; }
}
