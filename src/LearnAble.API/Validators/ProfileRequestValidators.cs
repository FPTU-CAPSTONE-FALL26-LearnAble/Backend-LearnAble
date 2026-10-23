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

public class StudentPreferencesRequestModelValidator : AbstractValidator<StudentPreferencesRequestModel>
{
    public StudentPreferencesRequestModelValidator()
    {
        RuleFor(x => x.VoiceCode).MaximumLength(100);
        RuleFor(x => x.SpeechRate).InclusiveBetween(0.5m, 2m).Must(x => decimal.Round(x, 2) == x);
        RuleFor(x => x.FontSize).InclusiveBetween((short)12, (short)48);
        RuleFor(x => x.ZoomPercent).InclusiveBetween((short)50, (short)300);
        RuleFor(x => x.ContrastTheme).IsInEnum();
        RuleFor(x => x.PreferredInputMethod).IsInEnum();
    }
}
