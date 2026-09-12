using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;

namespace LearnAble.BE.API.Validators;

public class CreateSpecializationRequestModelValidator : AbstractValidator<CreateSpecializationRequestModel>
{
    public CreateSpecializationRequestModelValidator()
    {
        RuleFor(x => x.MajorId).NotEmpty();
        RuleFor(x => x.SpecializationCode).NotEmpty().MaximumLength(20);
        RuleFor(x => x.SpecializationName).NotEmpty().MaximumLength(150);
    }
}

public class UpdateSpecializationRequestModelValidator : AbstractValidator<UpdateSpecializationRequestModel>
{
    public UpdateSpecializationRequestModelValidator()
    {
        RuleFor(x => x.SpecializationName).NotEmpty().MaximumLength(150);
    }
}
