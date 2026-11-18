namespace LearnAble.BE.Services.Settings;

public sealed class Judge0Settings
{
    public const string SectionName = "Judge0";

    public bool Enabled { get; set; }
    public string BaseUrl { get; set; } = string.Empty;
    public string AuthToken { get; set; } = string.Empty;
    public string PythonLanguageName { get; set; } = string.Empty;
    public int TimeoutSeconds { get; set; } = 15;

    public bool IsValid()
    {
        return !Enabled || (
            Uri.TryCreate(BaseUrl, UriKind.Absolute, out var uri) &&
            uri.Scheme == Uri.UriSchemeHttps &&
            string.IsNullOrEmpty(uri.UserInfo) &&
            string.IsNullOrEmpty(uri.Query) &&
            string.IsNullOrEmpty(uri.Fragment) &&
            !string.IsNullOrWhiteSpace(AuthToken) &&
            AuthToken.All(character => character is > ' ' and <= '~') &&
            !string.IsNullOrWhiteSpace(PythonLanguageName) &&
            TimeoutSeconds is >= 1 and <= 60);
    }
}
