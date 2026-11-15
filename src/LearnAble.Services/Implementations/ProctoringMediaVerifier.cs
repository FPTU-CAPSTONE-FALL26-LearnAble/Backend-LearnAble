using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Services.Implementations;

public sealed class ProctoringMediaVerifier : IProctoringMediaVerifier
{
    private readonly ProctoringSettings _settings;

    public ProctoringMediaVerifier(IOptions<ProctoringSettings> settings)
    {
        _settings = settings.Value;
    }

    public async Task<VerifiedProctoringMedia> VerifyAsync(Stream input, long expectedSize, string expectedSha256,
        long declaredDurationMs, CancellationToken cancellationToken)
    {
        var path = Path.Combine(Path.GetTempPath(), "learnable-proctoring-" + Guid.NewGuid().ToString("N") + ".mp4");
        try
        {
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            long size = 0;
            await using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true))
            {
                var buffer = new byte[81920];
                int count;
                while ((count = await input.ReadAsync(buffer, cancellationToken)) != 0)
                {
                    size += count;
                    if (size > expectedSize || size > _settings.MaxSegmentSizeBytes)
                    {
                        throw Invalid("UPLOAD_SIZE_MISMATCH", "Video size does not match the registered segment.");
                    }
                    hash.AppendData(buffer, 0, count);
                    await output.WriteAsync(buffer.AsMemory(0, count), cancellationToken);
                }
            }
            var digest = Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
            if (size != expectedSize || digest != expectedSha256)
            {
                throw Invalid("UPLOAD_CHECKSUM_MISMATCH", "Video size or checksum does not match the registered segment.");
            }
            var duration = await ProbeAsync(path, cancellationToken);
            if (duration <= 0 || duration > _settings.MaxSegmentDurationSeconds * 1000L || Math.Abs(duration - declaredDurationMs) > 2000)
            {
                throw Invalid("INVALID_VIDEO_DURATION", "Video duration exceeds the limit or differs from the registered duration.");
            }
            return new VerifiedProctoringMedia(size, duration, digest);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ProctoringException(ProctoringError.Unavailable, "MEDIA_VERIFICATION_UNAVAILABLE", "Video verification is temporarily unavailable.");
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    private async Task<long> ProbeAsync(string path, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(_settings.ProbeTimeoutSeconds));
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo(_settings.FfprobePath)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            }
        };
        foreach (var argument in new[]
        {
            "-v", "error", "-protocol_whitelist", "file", "-format_whitelist", "mov,mp4,m4a,3gp,3g2,mj2",
            "-enable_drefs", "0", "-show_entries", "format=duration:stream=codec_type,codec_name,width,height", "-of", "json", path
        })
        {
            process.StartInfo.ArgumentList.Add(argument);
        }
        var started = false;
        try
        {
            try
            {
                process.Start();
                started = true;
            }
            catch (Win32Exception)
            {
                throw new ProctoringException(ProctoringError.Unavailable, "MEDIA_VERIFICATION_UNAVAILABLE", "Install ffprobe on the API server to verify camera video.");
            }
            var outputTask = ReadBoundedAsync(process.StandardOutput, timeout.Token);
            var errorsTask = ReadBoundedAsync(process.StandardError, timeout.Token);
            await Task.WhenAll(outputTask, errorsTask, process.WaitForExitAsync(timeout.Token));
            if (process.ExitCode != 0)
            {
                throw Invalid("INVALID_VIDEO", "Upload a self-contained MP4/H.264 video without audio.");
            }
            using var json = JsonDocument.Parse(await outputTask);
            var streams = json.RootElement.GetProperty("streams").EnumerateArray().ToList();
            if (streams.Count != 1 || streams[0].GetProperty("codec_type").GetString() != "video" ||
                streams[0].GetProperty("codec_name").GetString() != "h264" ||
                !streams[0].TryGetProperty("width", out var width) || !streams[0].TryGetProperty("height", out var height) ||
                width.GetInt32() is < 1 or > 1920 || height.GetInt32() is < 1 or > 1920)
            {
                throw Invalid("INVALID_VIDEO", "Only MP4 with one H.264 video stream, no audio and dimensions up to 1920 pixels is supported.");
            }
            var text = json.RootElement.GetProperty("format").GetProperty("duration").GetString();
            if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) || !double.IsFinite(seconds))
            {
                throw Invalid("INVALID_VIDEO_DURATION", "Video duration is unavailable.");
            }
            return checked((long)Math.Round(seconds * 1000));
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException or OverflowException)
        {
            throw Invalid("INVALID_VIDEO", "Video metadata is invalid.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw Invalid("VIDEO_VERIFICATION_TIMEOUT", "Video verification exceeded its time limit.");
        }
        finally
        {
            if (started && !process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync(CancellationToken.None);
            }
        }
    }

    private static async Task<string> ReadBoundedAsync(StreamReader reader, CancellationToken cancellationToken)
    {
        var result = new StringBuilder();
        var buffer = new char[2048];
        int count;
        while ((count = await reader.ReadAsync(buffer.AsMemory(), cancellationToken)) != 0)
        {
            if (result.Length + count > 65536)
            {
                throw Invalid("INVALID_VIDEO", "Video metadata exceeds the supported limit.");
            }
            result.Append(buffer, 0, count);
        }
        return result.ToString();
    }

    private static ProctoringException Invalid(string code, string message)
    {
        return new ProctoringException(ProctoringError.Conflict, code, message);
    }
}
