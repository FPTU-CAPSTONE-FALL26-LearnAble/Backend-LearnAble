using System.Buffers.Binary;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.Services.Audio;

public static class LocalTtsWave
{
    public static double Validate(byte[] bytes)
    {
        var span = bytes.AsSpan();
        if (span.Length is <= 44 or > 32 * 1024 * 1024 || !span[..4].SequenceEqual("RIFF"u8) ||
            !span.Slice(8, 4).SequenceEqual("WAVE"u8) || BinaryPrimitives.ReadUInt32LittleEndian(span[4..]) != span.Length - 8)
        { throw new LocalTtsException(LocalTtsError.InvalidRequest, "Invalid PCM WAV audio."); }
        int rate = 0, align = 0, dataSize = 0, offset = 12;
        for (; offset + 8 <= span.Length;)
        {
            var size = BinaryPrimitives.ReadUInt32LittleEndian(span[(offset + 4)..]);
            if (size > span.Length - offset - 8) { throw new LocalTtsException(LocalTtsError.InvalidRequest, "Invalid WAV chunk."); }
            var chunk = span.Slice(offset + 8, (int)size);
            if (span.Slice(offset, 4).SequenceEqual("fmt "u8))
            {
                if (rate != 0 || size < 16 || BinaryPrimitives.ReadUInt16LittleEndian(chunk) != 1)
                { throw new LocalTtsException(LocalTtsError.InvalidRequest, "Expected one PCM format chunk."); }
                var channels = BinaryPrimitives.ReadUInt16LittleEndian(chunk[2..]);
                rate = BinaryPrimitives.ReadInt32LittleEndian(chunk[4..]);
                align = BinaryPrimitives.ReadUInt16LittleEndian(chunk[12..]);
                if (channels is < 1 or > 2 || rate is < 8000 or > 48000 || align != channels * 2 ||
                    BinaryPrimitives.ReadUInt16LittleEndian(chunk[14..]) != 16 || BinaryPrimitives.ReadInt32LittleEndian(chunk[8..]) != rate * align)
                { throw new LocalTtsException(LocalTtsError.InvalidRequest, "Unsupported WAV sample format."); }
            }
            if (span.Slice(offset, 4).SequenceEqual("data"u8))
            {
                if (rate == 0 || dataSize != 0) { throw new LocalTtsException(LocalTtsError.InvalidRequest, "Expected one WAV data chunk after its format."); }
                dataSize = (int)size;
            }
            offset += 8 + (int)size + ((int)size & 1);
        }
        if (offset != span.Length || align == 0 || dataSize == 0 || dataSize % align != 0)
        { throw new LocalTtsException(LocalTtsError.InvalidRequest, "Empty or malformed WAV audio."); }
        return (double)dataSize / rate / align;
    }
}
