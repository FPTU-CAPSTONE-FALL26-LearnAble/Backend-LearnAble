using System.Text.Json;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Settings;

namespace LearnAble.BE.Services.Audio;

internal static class ScenarioTts
{
    public static TtsQuestionVoiceDto Voice(ExamPaperScenarioAudioGeneration job, LocalTtsSettings settings) =>
        Resolve(settings, job.Language, job.VoiceId);

    public static TtsQuestionVoiceDto Resolve(LocalTtsSettings settings, string language, string? voiceId)
    {
        var voices = new[] { new TtsQuestionVoiceDto("vi", settings.VoiceId, settings.ModelId, settings.ModelVersion) }
            .Concat(settings.QuestionVoices.Select(v => new TtsQuestionVoiceDto(v.Language, v.VoiceId, v.ModelId, v.ModelVersion)));
        var voice = voices.FirstOrDefault(v => v.Language == language && (voiceId is null || v.VoiceId == voiceId));
        if (language is not ("vi" or "en") || voice is null)
        { throw new ExamAuthoringException(ExamError.InvalidRequest, "No configured scenario voice matches language and voiceId."); }
        if (!settings.AllowSmokeModel && IsSmoke(voice))
        { throw new ExamAuthoringException(ExamError.Conflict, "Smoke generation is disabled."); }
        return voice;
    }

    public static bool IsSmoke(TtsQuestionVoiceDto voice) => voice.ModelId == "smoke" || voice.ModelVersion.StartsWith("smoke", StringComparison.OrdinalIgnoreCase);

    public static bool Supports(TtsAgentRegistration device, TtsQuestionVoiceDto voice)
    {
        try
        {
            using var document = JsonDocument.Parse(device.Capabilities);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("jobTypes", out var types) || types.ValueKind != JsonValueKind.Array ||
                !types.EnumerateArray().Any(t => t.ValueKind == JsonValueKind.String && t.GetString() == "ExamPaperScenario")) { return false; }
            if (!root.TryGetProperty("models", out var models)) { return device.ModelVersion == voice.ModelVersion; }
            return models.ValueKind == JsonValueKind.Array && models.EnumerateArray().Any(m => m.ValueKind == JsonValueKind.Object &&
                m.TryGetProperty("modelId", out var id) && id.ValueKind == JsonValueKind.String && id.GetString() == voice.ModelId &&
                m.TryGetProperty("modelVersion", out var version) && version.ValueKind == JsonValueKind.String && version.GetString() == voice.ModelVersion);
        }
        catch (JsonException) { return false; }
    }
}
