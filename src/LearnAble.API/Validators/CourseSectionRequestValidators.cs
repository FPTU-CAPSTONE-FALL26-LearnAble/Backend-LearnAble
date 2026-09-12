using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;

namespace LearnAble.BE.API.Validators;

public class CreateCourseSectionRequestModelValidator : AbstractValidator<CreateCourseSectionRequestModel>
{
    public CreateCourseSectionRequestModelValidator()
    {
        RuleFor(x => x.SubjectId).NotEmpty();
        RuleFor(x => x.SemesterId).NotEmpty();
        RuleFor(x => x.SectionCode).NotEmpty().MaximumLength(20);
        RuleFor(x => x.Capacity).GreaterThan((short)0).When(x => x.Capacity.HasValue);
    }
}

public class UpdateCourseSectionRequestModelValidator : AbstractValidator<UpdateCourseSectionRequestModel>
{
    public UpdateCourseSectionRequestModelValidator()
    {
        RuleFor(x => x.Capacity).GreaterThan((short)0).When(x => x.Capacity.HasValue);
    }
}
