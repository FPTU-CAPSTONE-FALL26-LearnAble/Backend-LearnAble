namespace LearnAble.BE.Repositories.Interfaces;
public interface IAudioTranscoder
{
    Task<byte[]> WavToMp3Async(byte[] wav, CancellationToken ct);
}
