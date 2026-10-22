using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.Services.Audio;

public static class Mp3Upload
{
    public const long MaxBytes = 10 * 1024 * 1024;
    public const long MaxRequestBytes = MaxBytes + 1024 * 1024;

    public static async Task<MemoryStream> ReadAsync(string fileName, Stream input, CancellationToken ct)
    {
        if (!string.Equals(Path.GetExtension(fileName), ".mp3", StringComparison.OrdinalIgnoreCase))
            throw new InvalidRequestException("Only .mp3 files are supported.");
        var result = new MemoryStream();
        try
        {
            var buffer = new byte[81920];
            int count;
            while ((count = await input.ReadAsync(buffer, ct)) > 0)
            {
                if (result.Length + count > MaxBytes)
                    throw new InvalidRequestException("MP3 files must not exceed 10 MB.");
                await result.WriteAsync(buffer.AsMemory(0, count), ct);
            }
            if (!HasMp3Frame(result.GetBuffer().AsSpan(0, (int)result.Length)))
                throw new InvalidRequestException("The file does not contain a supported MP3 audio frame.");
            result.Position = 0;
            return result;
        }
        catch { result.Dispose(); throw; }
    }

    private static bool HasMp3Frame(ReadOnlySpan<byte> bytes)
    {
        var offset = 0;
        if (bytes.Length >= 3 && bytes[..3].SequenceEqual("ID3"u8))
        {
            if (bytes.Length < 10 || bytes[3] is < 2 or > 4) return false;
            for (var i = 6; i < 10; i++) if ((bytes[i] & 0x80) != 0) return false;
            var tagLength = (bytes[6] << 21) | (bytes[7] << 14) | (bytes[8] << 7) | bytes[9];
            offset = 10 + tagLength + (bytes[3] == 4 && (bytes[5] & 0x10) != 0 ? 10 : 0);
        }
        if (offset > bytes.Length - 4) return false;
        var header = bytes[offset..];
        if (header[0] != 0xff || (header[1] & 0xe0) != 0xe0) return false;
        var version = (header[1] >> 3) & 3;
        var layer = (header[1] >> 1) & 3;
        var bitrateIndex = header[2] >> 4;
        var sampleIndex = (header[2] >> 2) & 3;
        if (version == 1 || layer != 1 || bitrateIndex is 0 or 15 || sampleIndex == 3) return false;
        int[] rates = [44100, 48000, 32000];
        int[] mpeg1 = [0, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320];
        int[] mpeg2 = [0, 8, 16, 24, 32, 40, 48, 56, 64, 80, 96, 112, 128, 144, 160];
        var sampleRate = rates[sampleIndex] / (version == 3 ? 1 : version == 2 ? 2 : 4);
        var bitrate = (version == 3 ? mpeg1 : mpeg2)[bitrateIndex];
        var frameLength = (version == 3 ? 144000 : 72000) * bitrate / sampleRate + ((header[2] >> 1) & 1);
        return frameLength >= 4 && bytes.Length - offset >= frameLength;
    }
}
