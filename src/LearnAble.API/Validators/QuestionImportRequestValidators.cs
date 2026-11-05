using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;

namespace LearnAble.BE.API.Validators;

public sealed class QuestionImportValidationRequestModelValidator : AbstractValidator<QuestionImportValidationRequestModel>
{
    public QuestionImportValidationRequestModelValidator()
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

public sealed class QuestionImportRequestModelValidator : AbstractValidator<QuestionImportRequestModel>
{
    public QuestionImportRequestModelValidator()
    {
        Include(new QuestionImportValidationRequestModelValidator());
        When(request => request.AcknowledgeWarnings, () =>
        {
            RuleFor(request => request.ExpectedWarningFingerprint).NotEmpty().Matches("\\A[0-9a-fA-F]{64}\\z");
        });
        RuleFor(request => request.ExpectedFileSha256).NotEmpty().Matches("\\A[0-9a-fA-F]{64}\\z");
    }
}
