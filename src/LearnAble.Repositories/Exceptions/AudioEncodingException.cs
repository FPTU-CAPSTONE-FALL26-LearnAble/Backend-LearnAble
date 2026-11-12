namespace LearnAble.BE.Repositories.Exceptions;
public sealed class AudioEncodingException(bool unavailable) : Exception("MP3 encoding failed. Check FFmpeg availability and the source audio.")
{
    public bool Unavailable { get; } = unavailable;
}
