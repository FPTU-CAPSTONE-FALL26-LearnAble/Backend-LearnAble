using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;

namespace LearnAble.BE.API.Validators;

public class CreateSyllabusRequestModelValidator : AbstractValidator<CreateSyllabusRequestModel>
{
    public CreateSyllabusRequestModelValidator()
    {
        RuleFor(x => x.SubjectId).NotEmpty();
        RuleFor(x => x.SyllabusCode).NotEmpty().MaximumLength(30);
        RuleFor(x => x.SyllabusName).NotEmpty().MaximumLength(250);
        RuleFor(x => x.Version).NotEmpty().MaximumLength(20);
    }
}

public class UpdateSyllabusRequestModelValidator : AbstractValidator<UpdateSyllabusRequestModel>
{
    public UpdateSyllabusRequestModelValidator()
    {
        RuleFor(x => x.SyllabusName).NotEmpty().MaximumLength(250);
        RuleFor(x => x.Version).NotEmpty().MaximumLength(20);
    }
}
