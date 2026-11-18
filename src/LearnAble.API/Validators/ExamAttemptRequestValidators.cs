using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.Services.Enums;
using LearnAble.BE.Services.Implementations;

namespace LearnAble.BE.API.Validators;
// Shape and limit checks only; snapshot membership, revisions and deadlines are enforced by the service under the attempt lock.
internal static class ExamAttemptLimits
{
    public const long MaxSafeInteger = 9_007_199_254_740_991;
    public const int MaxSelectedOptions = 100;
}

public sealed class AnswerPayloadRequestModelValidator : AbstractValidator<AnswerPayloadRequestModel>
{
    public AnswerPayloadRequestModelValidator()
    {
        RuleFor(x => x.Kind).NotNull().IsInEnum();
        When(x => x.Kind == QuestionType.Coding, () =>
        {
            RuleFor(x => x.Text).Null();
            RuleFor(x => x.SelectedOptionIds).Null();
            RuleFor(x => x.SourceCode).Must((answer, source) =>
                LearnAble.BE.Services.Coding.CodingQuestionRules.IsValidSource(answer.LanguageCode, source));
        });
        When(x => x.Kind != QuestionType.Coding, () =>
        {
            RuleFor(x => x.SourceCode).Null();
            RuleFor(x => x.LanguageCode).Null();
        });
        When(x => x.Kind == QuestionType.Essay, () =>
        {
            RuleFor(x => x.Text).NotNull().MaximumLength(ExamAttemptService.MaxEssayLength);
            RuleFor(x => x.SelectedOptionIds).Null().WithMessage("Essay answers cannot select options.");
        });
        When(x => x.Kind is QuestionType.Single or QuestionType.Multiple, () =>
        {
            RuleFor(x => x.Text).Null().WithMessage("Choice answers cannot contain text.");
            RuleFor(x => x.SelectedOptionIds).NotNull()
                .Must(ids => ids!.Count <= ExamAttemptLimits.MaxSelectedOptions && ids.Distinct().Count() == ids.Count && !ids.Contains(Guid.Empty))
                .WithMessage("Selected options must be distinct, non-empty IDs.");
            RuleFor(x => x.SelectedOptionIds!.Count).LessThanOrEqualTo(1).When(x => x.Kind == QuestionType.Single && x.SelectedOptionIds is not null)
                .WithMessage("A single-choice answer selects at most one option.");
        });
    }
}

public sealed class SaveAnswerRequestModelValidator : AbstractValidator<SaveAnswerRequestModel>
{
    public SaveAnswerRequestModelValidator()
    {
        RuleFor(x => x.OperationId).NotNull().NotEqual(Guid.Empty);
        RuleFor(x => x.BaseRevision).NotNull().InclusiveBetween(0, ExamAttemptLimits.MaxSafeInteger - 1);
        RuleFor(x => x.Revision).NotNull().Equal(x => x.BaseRevision + 1).WithMessage("Revision must equal baseRevision + 1.");
        RuleFor(x => x.Answer).NotNull().SetValidator(new AnswerPayloadRequestModelValidator()!);
    }
}

public sealed class FinalAnswerRequestModelValidator : AbstractValidator<FinalAnswerRequestModel>
{
    public FinalAnswerRequestModelValidator()
    {
        RuleFor(x => x.OperationId).NotNull().NotEqual(Guid.Empty);
        RuleFor(x => x.AttemptQuestionId).NotNull().NotEqual(Guid.Empty);
        RuleFor(x => x.BaseRevision).NotNull().InclusiveBetween(0, ExamAttemptLimits.MaxSafeInteger - 1);
        RuleFor(x => x.Revision).NotNull().Equal(x => x.BaseRevision + 1).WithMessage("Revision must equal baseRevision + 1.");
        RuleFor(x => x.Answer).NotNull().SetValidator(new AnswerPayloadRequestModelValidator()!);
    }
}

public sealed class SubmitAttemptRequestModelValidator : AbstractValidator<SubmitAttemptRequestModel>
{
    public SubmitAttemptRequestModelValidator()
    {
        RuleFor(x => x.OperationId).NotNull().NotEqual(Guid.Empty);
        RuleFor(x => x.FinalAnswers).NotNull();
        RuleFor(x => x.FinalAnswers!.Count).LessThanOrEqualTo(ExamAttemptService.MaxFinalAnswers).When(x => x.FinalAnswers is not null);
        RuleForEach(x => x.FinalAnswers).NotNull().SetValidator(new FinalAnswerRequestModelValidator());
    }
}

public sealed class OperationStatusRequestModelValidator : AbstractValidator<OperationStatusRequestModel>
{
    public OperationStatusRequestModelValidator()
    {
        RuleFor(x => x.OperationIds).NotNull()
            .Must(ids => ids!.Count is >= 1 and <= ExamAttemptService.MaxOperationStatusIds && ids.Distinct().Count() == ids.Count && !ids.Contains(Guid.Empty))
            .WithMessage($"Provide 1 to {ExamAttemptService.MaxOperationStatusIds} distinct, non-empty operation IDs.");
    }
}
