namespace LearnAble.BE.Services.Exceptions;

public sealed class AudioConflictException : Exception
{
    public AudioConflictException() : base("Audio changed concurrently. Reload and retry the operation.")
    {
    }
}
