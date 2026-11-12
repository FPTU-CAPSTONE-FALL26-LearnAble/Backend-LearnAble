using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Repositories.Storage;
using LearnAble.BE.Services.Audio;
using Xunit;
namespace LearnAble.BE.Tests;
public sealed class FfmpegAudioTranscoderTests
{
    internal static byte[] Wave()
    {
        using var memory = new MemoryStream(); using var writer = new BinaryWriter(memory);
        const int samples = 1600; writer.Write("RIFF"u8); writer.Write(36 + samples * 2); writer.Write("WAVEfmt "u8);
        writer.Write(16); writer.Write((short)1); writer.Write((short)1); writer.Write(8000); writer.Write(16000); writer.Write((short)2); writer.Write((short)16);
        writer.Write("data"u8); writer.Write(samples * 2);
        for (var i = 0; i < samples; i++) writer.Write((short)(Math.Sin(2 * Math.PI * 440 * i / 8000) * 12000));
        return memory.ToArray();
    }
    [Fact]
    public async Task RealWaveConvertsToAValidMp3Upload()
    {
        var mp3 = await new FfmpegAudioTranscoder().WavToMp3Async(Wave(), default);
        Assert.False(mp3.AsSpan(0, 4).SequenceEqual("RIFF"u8));
        using var bytes = new MemoryStream(mp3); using var validated = await Mp3Upload.ReadAsync("tts.mp3", bytes, default);
        Assert.Equal(mp3.Length, validated.Length);
    }
    [Fact]
    public async Task InvalidWaveAndCancellationNeverProduceReadyAudio()
    {
        var encoder = new FfmpegAudioTranscoder();
        await Assert.ThrowsAsync<AudioEncodingException>(() => encoder.WavToMp3Async([1, 2, 3], default));
        using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => encoder.WavToMp3Async(Wave(), cancelled.Token));
    }
}
