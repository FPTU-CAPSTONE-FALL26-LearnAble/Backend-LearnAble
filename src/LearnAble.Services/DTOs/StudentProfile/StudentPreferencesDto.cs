using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.Services.DTOs;
public record StudentPreferencesDto(
    string? VoiceCode = null,
    decimal SpeechRate = 1m,
    short FontSize = 16,
    short ZoomPercent = 100,
    ContrastTheme ContrastTheme = ContrastTheme.Default,
    PreferredInputMethod PreferredInputMethod = PreferredInputMethod.Keyboard,
    bool AudioFeedbackEnabled = true
);
