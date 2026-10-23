using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Validation;

public static class StudentPreferencesValidation
{
    public static void Validate(StudentPreferencesDto request)
    {
        if (request.VoiceCode?.Length > 100 || request.SpeechRate is < 0.5m or > 2m || decimal.Round(request.SpeechRate, 2) != request.SpeechRate || request.FontSize is < 12 or > 48 || request.ZoomPercent is < 50 or > 300 || !Enum.IsDefined(request.ContrastTheme) || !Enum.IsDefined(request.PreferredInputMethod))
        {
            throw new InvalidRequestException("Invalid preferences: voiceCode <= 100 characters, speechRate 0.50-2.00 (2 decimals), fontSize 12-48, zoomPercent 50-300, and defined theme/input method are required.");
        }
    }
}
