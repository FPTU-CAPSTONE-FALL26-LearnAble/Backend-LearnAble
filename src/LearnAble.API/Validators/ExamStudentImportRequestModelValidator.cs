using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;

namespace LearnAble.BE.API.Validators;

public sealed class ExamStudentImportRequestModelValidator : AbstractValidator<ExamStudentImportRequestModel>
{
    public ExamStudentImportRequestModelValidator()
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
