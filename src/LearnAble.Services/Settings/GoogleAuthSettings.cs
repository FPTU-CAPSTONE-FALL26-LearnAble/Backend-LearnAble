namespace LearnAble.BE.Services.Settings;

public sealed class GoogleAuthSettings
{
    public bool Enabled { get; set; }
    public string ClientId { get; set; } = string.Empty;
}
