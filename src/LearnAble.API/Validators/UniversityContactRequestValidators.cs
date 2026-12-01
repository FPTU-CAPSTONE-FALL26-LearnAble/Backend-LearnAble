using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;
namespace LearnAble.BE.API.Validators;
public sealed class CreateUniversityContactRequestValidator : AbstractValidator<CreateUniversityContactRequestModel>
{
    public CreateUniversityContactRequestValidator()
    {
        RuleFor(x => x.UniversityName).NotEmpty().MaximumLength(250);
        RuleFor(x => x.ContactName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.ContactEmail).NotEmpty().MaximumLength(254).EmailAddress();
        RuleFor(x => x.ContactPhone).NotEmpty().MaximumLength(30).Matches(@"^\+?[0-9() .-]{6,30}$");
        RuleFor(x => x.Message).NotEmpty().MaximumLength(4000);
    }
}
public sealed class UpdateUniversityContactRequestValidator : AbstractValidator<UpdateUniversityContactRequestModel>
{
    public UpdateUniversityContactRequestValidator()
    {
        RuleFor(x => x.Status).NotNull().IsInEnum();
        RuleFor(x => x.AdminNote).MaximumLength(4000);
    }
}
public sealed class UniversityContactQueryValidator : AbstractValidator<UniversityContactQueryRequestModel>
{
    public UniversityContactQueryValidator()
    {
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.PageNumber).InclusiveBetween(1, 100000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}
