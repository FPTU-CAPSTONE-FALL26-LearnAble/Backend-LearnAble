using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;

namespace LearnAble.BE.API.Validators;

public sealed class GoogleLoginRequestModelValidator : AbstractValidator<GoogleLoginRequestModel>
{
    public GoogleLoginRequestModelValidator() => RuleFor(x => x.IdToken).NotEmpty().MaximumLength(16_384);
}

public sealed class LinkGoogleRequestModelValidator : AbstractValidator<LinkGoogleRequestModel>
{
    public LinkGoogleRequestModelValidator()
    {
        RuleFor(x => x.IdToken).NotEmpty().MaximumLength(16_384);
        RuleFor(x => x.Password).NotEmpty().MaximumLength(1024);
    }
}

public class LoginRequestModelValidator : AbstractValidator<LoginRequestModel>
{
    public LoginRequestModelValidator()
    {
        RuleFor(x => x.Identifier).NotEmpty();
        RuleFor(x => x.Password).NotEmpty();
    }
}

public class RefreshTokenRequestModelValidator : AbstractValidator<RefreshTokenRequestModel>
{
    public RefreshTokenRequestModelValidator()
    {
        RuleFor(x => x.RefreshToken).NotEmpty();
    }
}

public class LogoutRequestModelValidator : AbstractValidator<LogoutRequestModel>
{
    public LogoutRequestModelValidator()
    {
        RuleFor(x => x.RefreshToken).NotEmpty();
    }
}
