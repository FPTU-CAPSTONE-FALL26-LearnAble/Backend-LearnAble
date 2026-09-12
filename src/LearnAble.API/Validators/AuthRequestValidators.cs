using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;

namespace LearnAble.BE.API.Validators;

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
