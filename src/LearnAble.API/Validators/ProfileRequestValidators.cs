using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;

namespace LearnAble.BE.API.Validators;

public class CreateLecturerProfileRequestModelValidator : AbstractValidator<CreateLecturerProfileRequestModel>
{
    public CreateLecturerProfileRequestModelValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.AcademicRank).MaximumLength(50);
        RuleFor(x => x.OfficeRoom).MaximumLength(50);
        RuleFor(x => x.HireDate)
            .LessThanOrEqualTo(DateOnly.FromDateTime(DateTime.UtcNow))
            .When(x => x.HireDate.HasValue);
    }
}

public class UpdateLecturerProfileRequestModelValidator : AbstractValidator<UpdateLecturerProfileRequestModel>
{
    public UpdateLecturerProfileRequestModelValidator()
    {
        RuleFor(x => x.AcademicRank).MaximumLength(50);
        RuleFor(x => x.OfficeRoom).MaximumLength(50);
        RuleFor(x => x.HireDate)
            .LessThanOrEqualTo(DateOnly.FromDateTime(DateTime.UtcNow))
            .When(x => x.HireDate.HasValue);
    }
}

public class CreateStudentProfileRequestModelValidator : AbstractValidator<CreateStudentProfileRequestModel>
{
    public CreateStudentProfileRequestModelValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.MajorId).NotEmpty();
        RuleFor(x => x.CurriculumId).NotEmpty();
        RuleFor(x => x.IntakeYear).InclusiveBetween((short)2000, (short)2100);
        RuleFor(x => x.CurrentSemester).InclusiveBetween((short)1, (short)20);
    }
}

public class UpdateStudentProfileRequestModelValidator : AbstractValidator<UpdateStudentProfileRequestModel>
{
    public UpdateStudentProfileRequestModelValidator()
    {
        RuleFor(x => x.CurrentSemester).InclusiveBetween((short)1, (short)20);
    }
}

public class ChangeEnrollmentStatusRequestModelValidator : AbstractValidator<ChangeEnrollmentStatusRequestModel>
{
    public ChangeEnrollmentStatusRequestModelValidator()
    {
        RuleFor(x => x.Status).IsInEnum();
    }
}
