using FluentValidation;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Validators;

public class CreateUserRequestValidator : AbstractValidator<CreateUserRequest>
{
    public CreateUserRequestValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(255);
        RuleFor(x => x.Password).NotEmpty().MinimumLength(6);
        RuleFor(x => x.DateOfBirth).LessThan(DateOnly.FromDateTime(DateTime.UtcNow));
        RuleFor(x => x.Phone).MaximumLength(20);
        RuleFor(x => x.Gender).MaximumLength(10);
        RuleFor(x => x.Role).IsInEnum();
        RuleFor(x => x.UserCode).NotEmpty().MaximumLength(20);
    }
}
