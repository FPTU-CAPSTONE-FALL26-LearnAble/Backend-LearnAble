using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;

namespace LearnAble.BE.API.Validators;

public sealed class ExamShiftAllocationRequestModelValidator : AbstractValidator<ExamShiftAllocationRequestModel>
{
    public ExamShiftAllocationRequestModelValidator()
    {
        RuleFor(request => request.RequestId).NotEmpty();
        RuleFor(request => request.Students).NotNull().Must(students => students is { Count: > 0 and <= 10000 });
        When(request => request.Students is not null, () =>
        {
            RuleForEach(request => request.Students).NotNull();
            RuleForEach(request => request.Students).ChildRules(student =>
            {
                student.RuleFor(selection => selection.StudentId).NotEmpty();
                student.RuleFor(selection => selection.ExtraTimeMinutes).InclusiveBetween(0, 1440);
                student.RuleFor(selection => selection.AccommodationNotes).MaximumLength(2000);
            });
        });
        RuleFor(request => request.LecturerIds).NotNull().Must(ids => ids is { Count: > 0 and <= 500 });
        RuleFor(request => request.InvigilatorsPerRoom).InclusiveBetween(1, 10);
    }
}

public sealed class ApplyExamShiftAllocationRequestModelValidator : AbstractValidator<ApplyExamShiftAllocationRequestModel>
{
    public ApplyExamShiftAllocationRequestModelValidator()
    {
        Include(new ExamShiftAllocationRequestModelValidator());
        RuleFor(request => request.ExpectedPlanHash).NotEmpty().Length(64).Must(hash => hash is not null && hash.All(Uri.IsHexDigit));
    }
}

public sealed class ExamInvigilatorImportRequestModelValidator : AbstractValidator<ExamInvigilatorImportRequestModel>
{
    public ExamInvigilatorImportRequestModelValidator()
    {
        RuleFor(request => request.File).NotNull();
        When(request => request.File is not null, () =>
        {
            RuleFor(request => request.File.Length).GreaterThan(0);
            RuleFor(request => request.File.FileName)
                .Must(name => string.Equals(Path.GetExtension(name), ".xlsx", StringComparison.OrdinalIgnoreCase))
                .WithMessage("Only .xlsx workbooks are supported.");
        });
    }
}
