namespace LearnAble.BE.API.Models.RequestModel;

public sealed record GoogleLoginRequestModel(string IdToken);
public sealed record LinkGoogleRequestModel(string IdToken, string Password);

public class LoginRequestModel
{
    public string Identifier { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}

public class RefreshTokenRequestModel
{
    public string RefreshToken { get; set; } = string.Empty;
}

public class LogoutRequestModel
{
    public string RefreshToken { get; set; } = string.Empty;
}
