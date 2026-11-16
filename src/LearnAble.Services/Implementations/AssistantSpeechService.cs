using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Services.Implementations;

public sealed class AssistantSpeechService(
    ILearningAssistantService assistant, ITtsClient tts, IAudioObjectStorage storage,
    IOptions<TtsSettings> ttsOptions, IOptions<S3AudioSettings> storageOptions,
    IOptions<LearningAssistantSettings> assistantOptions) : IAssistantSpeechService
{
    public async Task<AssistantSpeechDto> GenerateAsync(Guid conversationId, Guid messageId, CancellationToken ct)
    {
        // Authorize even when disabled or cached. Never accept arbitrary client text for synthesis.
        var text = await assistant.GetSpeechTextAsync(conversationId, messageId, ct);
        var settings = assistantOptions.Value;
        if (!settings.SpeechEnabled || !ttsOptions.Value.Enabled)
            throw new LearningAssistantException(AssistantError.Unavailable, "Assistant speech is unavailable.");
        if (text.Length > 12000)
            throw new LearningAssistantException(AssistantError.Invalid, "The answer exceeds the 12000 character speech limit.");

        var fingerprint = JsonSerializer.Serialize(new { text, ttsOptions.Value.Voice, settings.SpeechCacheVersion });
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(fingerprint))).ToLowerInvariant();
        var bucket = storageOptions.Value.BucketName;
        var key = $"{storageOptions.Value.KeyPrefix.Trim('/')}/assistant/{conversationId:N}/{messageId:N}/{hash}.wav";
        try
        {
            if (!await storage.ExistsAsync(bucket, key, ct))
            {
                var result = await tts.SynthesizeAsync(text, ttsOptions.Value.Voice, ct);
                if (result.Audio.Length == 0 || result.ContentType != "audio/wav")
                    throw new LearningAssistantException(AssistantError.Unavailable, "Assistant speech is unavailable.");
                using var audio = new MemoryStream(result.Audio, writable: false);
                await storage.UploadAsync(bucket, key, audio, "audio/wav", ct);
            }
            // Synthesis may take minutes: recheck access and current citations before issuing a bearer URL.
            var current = await assistant.GetSpeechTextAsync(conversationId, messageId, ct);
            if (!string.Equals(current, text, StringComparison.Ordinal))
                throw new LearningAssistantException(AssistantError.Conflict, "The answer changed. Please retry.");
            var expiresAt = DateTimeOffset.UtcNow.AddMinutes(5);
            return new(await storage.GetReadUrlAsync(bucket, key, expiresAt, ct), expiresAt);
        }
        catch (TtsException)
        {
            throw new LearningAssistantException(AssistantError.Unavailable, "Assistant speech is unavailable. The text answer remains available.");
        }
    }
}
