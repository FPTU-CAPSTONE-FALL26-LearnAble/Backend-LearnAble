using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;

namespace LearnAble.BE.API.Validators;

public class CreateSemesterRequestModelValidator : AbstractValidator<CreateSemesterRequestModel>
{
    public CreateSemesterRequestModelValidator()
    {
        RuleFor(x => x.UniversityId).NotEmpty();
        RuleFor(x => x.SemesterCode).NotEmpty().MaximumLength(10);
        RuleFor(x => x.SemesterName).NotEmpty().MaximumLength(50);
        RuleFor(x => x.AcademicYear).NotEmpty().MaximumLength(9);
        RuleFor(x => x.StartDate).NotEmpty();
        // Mirrors the ck_semester_dates check constraint.
        RuleFor(x => x.EndDate).GreaterThan(x => x.StartDate);
    }
}

public class UpdateSemesterRequestModelValidator : AbstractValidator<UpdateSemesterRequestModel>
{
    public UpdateSemesterRequestModelValidator()
    {
        RuleFor(x => x.SemesterName).NotEmpty().MaximumLength(50);
        RuleFor(x => x.AcademicYear).NotEmpty().MaximumLength(9);
        RuleFor(x => x.StartDate).NotEmpty();
        RuleFor(x => x.EndDate).GreaterThan(x => x.StartDate);
    }
}
