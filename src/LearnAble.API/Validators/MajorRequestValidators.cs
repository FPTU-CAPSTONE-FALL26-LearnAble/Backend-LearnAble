using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;

namespace LearnAble.BE.API.Validators;

public class CreateMajorRequestModelValidator : AbstractValidator<CreateMajorRequestModel>
{
    public CreateMajorRequestModelValidator()
    {
        RuleFor(x => x.DepartmentId).NotEmpty();
        RuleFor(x => x.MajorCode).NotEmpty().MaximumLength(20);
        RuleFor(x => x.MajorName).NotEmpty().MaximumLength(150);
    }
}

public class UpdateMajorRequestModelValidator : AbstractValidator<UpdateMajorRequestModel>
{
    public UpdateMajorRequestModelValidator()
    {
        RuleFor(x => x.MajorName).NotEmpty().MaximumLength(150);
    }
}
