using System.Text.Json;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.Services.Implementations;

public sealed partial class LocalTtsService
{
    private IReadOnlyList<TtsQuestionVoiceDto> QuestionVoices() =>
        new[] { new TtsQuestionVoiceDto("vi", _settings.VoiceId, _settings.ModelId, _settings.ModelVersion) }
            .Concat(_settings.QuestionVoices.Select(v => new TtsQuestionVoiceDto(v.Language, v.VoiceId, v.ModelId, v.ModelVersion))).ToArray();

    private TtsQuestionVoiceDto ResolveQuestionVoice(TtsQuestionGenerateDto request)
    {
        if (request.Language is not ("vi" or "en"))
        { throw Error(LocalTtsError.InvalidRequest, "Language must be vi or en."); }
        var voice = QuestionVoices().FirstOrDefault(v => v.Language == request.Language && (request.VoiceId is null || v.VoiceId == request.VoiceId))
            ?? throw Error(LocalTtsError.InvalidRequest, "No configured question voice matches the selected language and voiceId.");
        if ((voice.ModelId == "smoke" || voice.ModelVersion.StartsWith("smoke", StringComparison.OrdinalIgnoreCase)) && !_settings.AllowSmokeModel)
        { throw Error(LocalTtsError.Conflict, "Smoke generation is disabled."); }
        return voice;
    }

    private TtsQuestionVoiceDto JobVoice(QuestionAudioGeneration job) =>
        new(job.LocalLanguage ?? "vi", job.Voice ?? _settings.VoiceId, job.LocalModelId ?? _settings.ModelId, job.ModelVersion ?? _settings.ModelVersion);

    private bool SameVoice(QuestionAudioGeneration job, TtsQuestionVoiceDto voice) => JobVoice(job) == voice;

    private static bool SupportsQuestionModel(TtsAgentRegistration device, TtsQuestionVoiceDto voice)
    {
        // A legacy Agent reports one loaded model version. A multi-model Agent advertises exact pairs.
        try
        {
            using var document = JsonDocument.Parse(device.Capabilities);
            if (document.RootElement.ValueKind == JsonValueKind.Object && document.RootElement.TryGetProperty("models", out var models))
            {
                if (models.ValueKind != JsonValueKind.Array) { return false; }
                return models.EnumerateArray().Any(model => model.ValueKind == JsonValueKind.Object &&
                    model.TryGetProperty("modelId", out var id) && id.ValueKind == JsonValueKind.String && id.GetString() == voice.ModelId &&
                    model.TryGetProperty("modelVersion", out var version) && version.ValueKind == JsonValueKind.String && version.GetString() == voice.ModelVersion);
            }
        }
        catch (JsonException) { /* Existing Agents may use a plain-text capabilities string. */ }
        return device.ModelVersion == voice.ModelVersion;
    }
}
