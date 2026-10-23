using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.API.Models.ResponseModel;

public sealed record StudentPreferencesResponseModel(
    string? VoiceCode,
    decimal SpeechRate,
    short FontSize,
    short ZoomPercent,
    ContrastTheme ContrastTheme,
    PreferredInputMethod PreferredInputMethod,
    bool AudioFeedbackEnabled
);
