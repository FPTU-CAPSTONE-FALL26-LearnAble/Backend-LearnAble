using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;

namespace LearnAble.BE.API.Validators;

public class CreateDepartmentRequestModelValidator : AbstractValidator<CreateDepartmentRequestModel>
{
    public CreateDepartmentRequestModelValidator()
    {
        RuleFor(x => x.UniversityId).NotEmpty();
        RuleFor(x => x.DepartmentCode).NotEmpty().MaximumLength(20);
        RuleFor(x => x.DepartmentName).NotEmpty().MaximumLength(150);
    }
}

public class UpdateDepartmentRequestModelValidator : AbstractValidator<UpdateDepartmentRequestModel>
{
    public UpdateDepartmentRequestModelValidator()
    {
        RuleFor(x => x.DepartmentName).NotEmpty().MaximumLength(150);
    }
}
