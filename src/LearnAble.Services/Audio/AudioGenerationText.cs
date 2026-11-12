using System.Security.Cryptography;
using System.Text;

namespace LearnAble.BE.Services.Audio;

/// <summary>Text and storage-key rules shared by question authoring and the TTS worker.</summary>
public static class AudioGenerationText
{
    public const string TtsFolder = "tts";

    /// <summary>
    /// Options are shuffled per attempt and labelled A/B/C at exam time, so a segment is read exactly as
    /// authored: no "Question N" or "Answer B" prefix is ever added to the spoken text.
    /// </summary>
    public static string Normalize(string? text)
    {
        return (text ?? string.Empty).Trim();
    }

    public static string Hash(string? text)
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Normalize(text)))).ToLowerInvariant();
    }

    /// <summary>Content-addressed key: identical text, voice and model share one object, so uploads are skipped.</summary>
    public static string StorageKey(string? prefix, string cacheKey)
    {
        return $"{Root(prefix)}{TtsFolder}/mp3-v1/{cacheKey}.mp3";
    }

    /// <summary>
    /// TTS objects can be shared by many questions, options and universities. Per-question delete and replace
    /// flows must never remove them; frozen exams copy audio to their own keys and are unaffected.
    /// </summary>
    public static bool IsSharedTtsObject(string? prefix, string? key)
    {
        return key is not null && key.StartsWith($"{Root(prefix)}{TtsFolder}/", StringComparison.Ordinal);
    }

    private static string Root(string? prefix)
    {
        var trimmed = (prefix ?? string.Empty).Trim('/');
        return trimmed.Length == 0 ? string.Empty : trimmed + "/";
    }
}
