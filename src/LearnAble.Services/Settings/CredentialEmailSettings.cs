namespace LearnAble.BE.Services.Settings;

public sealed class CredentialEmailSettings
{
    public bool Enabled { get; set; }
    public string Region { get; set; } = "ap-southeast-1";
    public string FromAddress { get; set; } = "";
    public string LoginUrl { get; set; } = "";
    public int MaxAttempts { get; set; } = 5;
}
