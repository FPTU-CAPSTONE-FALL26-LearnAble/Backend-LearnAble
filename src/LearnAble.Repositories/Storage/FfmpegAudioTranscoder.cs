using System.ComponentModel;
using System.Diagnostics;
using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Repositories.Interfaces;
namespace LearnAble.BE.Repositories.Storage;

/// <summary>Bounded, shell-free conversion; only pipe input is permitted, with no external media URLs.</summary>
public sealed class FfmpegAudioTranscoder : IAudioTranscoder
{
    public async Task<byte[]> WavToMp3Async(byte[] wav, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (wav.Length is 0 or > 64 * 1024 * 1024) throw new AudioEncodingException(false);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct); timeout.CancelAfter(TimeSpan.FromSeconds(60));
        using var process = new Process { StartInfo = new ProcessStartInfo("ffmpeg") { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true } };
        foreach (var arg in new[] { "-nostdin", "-hide_banner", "-loglevel", "error", "-protocol_whitelist", "pipe", "-f", "wav", "-i", "pipe:0", "-map", "0:a:0", "-vn", "-map_metadata", "-1", "-codec:a", "libmp3lame", "-b:a", "128k", "-f", "mp3", "pipe:1" })
            process.StartInfo.ArgumentList.Add(arg);
        try
        {
            if (!process.Start()) throw new AudioEncodingException(true);
            var output = Read(process.StandardOutput.BaseStream, 10 * 1024 * 1024, timeout.Token, timeout.Cancel);
            var errors = Read(process.StandardError.BaseStream, 64 * 1024, timeout.Token, timeout.Cancel);
            var input = Write(process.StandardInput.BaseStream, wav, timeout.Token);
            await Task.WhenAll(input, output, errors, process.WaitForExitAsync(timeout.Token));
            if (process.ExitCode != 0 || output.Result.Length == 0) throw new AudioEncodingException(false);
            return output.Result;
        }
        catch (Win32Exception) { throw new AudioEncodingException(true); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new AudioEncodingException(false); }
        catch (IOException) { throw new AudioEncodingException(false); }
        finally
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
        }
    }
    private static async Task Write(Stream stream, byte[] content, CancellationToken ct)
    { try { await stream.WriteAsync(content, ct); await stream.FlushAsync(ct); } finally { stream.Close(); } }
    private static async Task<byte[]> Read(Stream stream, int limit, CancellationToken ct, Action cancel)
    {
        using var output = new MemoryStream(); var buffer = new byte[81920]; int count;
        while ((count = await stream.ReadAsync(buffer, ct)) > 0)
        { if (output.Length + count > limit) { cancel(); throw new AudioEncodingException(false); } await output.WriteAsync(buffer.AsMemory(0, count), ct); }
        return output.ToArray();
    }
}
