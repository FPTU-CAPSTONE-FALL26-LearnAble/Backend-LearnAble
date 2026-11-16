namespace LearnAble.BE.Services.Exceptions;

public enum AssistantError { Invalid, Forbidden, NotFound, NotReady, Conflict, RateLimited, Unavailable, InvalidGeneration }
public sealed class LearningAssistantException(AssistantError error, string message) : Exception(message)
{
    public AssistantError Error { get; } = error;
}

