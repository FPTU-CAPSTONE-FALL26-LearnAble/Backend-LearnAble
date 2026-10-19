using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;

namespace LearnAble.BE.API.Validators;

public class CreateSubjectRequestModelValidator : AbstractValidator<CreateSubjectRequestModel>
{
    public CreateSubjectRequestModelValidator()
    {
        RuleFor(x => x.UniversityId).NotEmpty();
        RuleFor(x => x.SubjectCode).NotEmpty().MaximumLength(20);
        RuleFor(x => x.SubjectNameEn).NotEmpty().MaximumLength(200);
        RuleFor(x => x.SubjectNameVi).MaximumLength(200);
    }
}

public class UpdateSubjectRequestModelValidator : AbstractValidator<UpdateSubjectRequestModel>
{
    public UpdateSubjectRequestModelValidator()
    {
        RuleFor(x => x.SubjectNameEn).NotEmpty().MaximumLength(200);
        RuleFor(x => x.SubjectNameVi).MaximumLength(200);
    }
}
