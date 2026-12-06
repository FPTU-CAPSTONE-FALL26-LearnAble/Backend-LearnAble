namespace LearnAble.BE.Services.Settings;

public sealed class CredentialEmailSettings
{
    public bool Enabled { get; set; }
    public string Provider { get; set; } = "Ses";
    public SmtpEmailSettings Smtp { get; set; } = new();
    public string Region { get; set; } = "ap-southeast-1";
    public string FromAddress { get; set; } = "";
    public string LoginUrl { get; set; } = "";
    public int MaxAttempts { get; set; } = 5;

    public bool IsValid() => MaxAttempts is >= 1 and <= 10 &&
        (Provider.Equals("Ses", StringComparison.OrdinalIgnoreCase) || Provider.Equals("Smtp", StringComparison.OrdinalIgnoreCase)) &&
        (!Enabled || System.Net.Mail.MailAddress.TryCreate(FromAddress, out _) &&
            (string.IsNullOrWhiteSpace(LoginUrl) || Uri.TryCreate(LoginUrl, UriKind.Absolute, out var url) && url.Scheme == "https") &&
            (Provider.Equals("Ses", StringComparison.OrdinalIgnoreCase) ? !string.IsNullOrWhiteSpace(Region) : Smtp.IsValid()));
}

public sealed class SmtpEmailSettings
{
    public string Host { get; set; } = "smtp.gmail.com";
    public int Port { get; set; } = 587;
    public string Security { get; set; } = "StartTls";
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";

    public bool IsValid() => !string.IsNullOrWhiteSpace(Host) && Port is >= 1 and <= 65535 &&
        (Security.Equals("StartTls", StringComparison.OrdinalIgnoreCase) || Security.Equals("SslOnConnect", StringComparison.OrdinalIgnoreCase)) &&
        !string.IsNullOrWhiteSpace(Username) && !string.IsNullOrWhiteSpace(Password);
}
