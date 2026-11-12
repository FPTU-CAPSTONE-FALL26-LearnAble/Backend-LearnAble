using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;

namespace LearnAble.BE.API.Validators;

public sealed class UserShortcutRequestModelValidator : AbstractValidator<UserShortcutRequestModel>
{
    public UserShortcutRequestModelValidator()
    {
        RuleFor(request => request.ActionCode).NotEmpty().MaximumLength(64);
        RuleFor(request => request.KeyCombination).NotEmpty().MaximumLength(64);
        RuleFor(request => request.IsEnabled).NotNull();
    }
}
