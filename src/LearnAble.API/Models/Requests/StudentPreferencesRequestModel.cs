using LearnAble.BE.Repositories.Enums;
namespace LearnAble.BE.API.Models.RequestModel;
public class StudentPreferencesRequestModel
{
    public string? VoiceCode { get; set; }
    public decimal SpeechRate { get; set; } = 1.0m;
    public short FontSize { get; set; } = 16;
    public short ZoomPercent { get; set; } = 100;
    public ContrastTheme ContrastTheme { get; set; } = ContrastTheme.Default;
    public PreferredInputMethod PreferredInputMethod { get; set; } = PreferredInputMethod.Keyboard;
    public bool AudioFeedbackEnabled { get; set; } = true;
}
