using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.Services.Curriculums.Import;

namespace LearnAble.BE.API.Validators;

public sealed class CurriculumImportRequestValidator : AbstractValidator<CurriculumImportRequestModel>
{
    public CurriculumImportRequestValidator()
    {
        RuleFor(r => r.File).NotNull();
        When(r => r.File is not null, () =>
        {
            RuleFor(r => r.File.Length).GreaterThan(0).LessThanOrEqualTo(CurriculumImportWorkbook.MaximumFileBytes);
            RuleFor(r => r.File.FileName).Must(n => Path.GetExtension(n).Equals(".xlsx", StringComparison.OrdinalIgnoreCase)).WithMessage("Only .xlsx workbooks are supported.");
        });
    }
}
