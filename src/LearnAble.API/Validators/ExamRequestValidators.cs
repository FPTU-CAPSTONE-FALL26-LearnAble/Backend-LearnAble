using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;

namespace LearnAble.BE.API.Validators;
public sealed class ExamTypeRequestModelValidator : AbstractValidator<ExamTypeRequestModel>
{
    public ExamTypeRequestModelValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(40);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(250);
    }
}

public sealed class ExamSubjectRequestModelValidator : AbstractValidator<ExamSubjectRequestModel>
{
    public ExamSubjectRequestModelValidator()
    {
        RuleFor(x => x.Purpose).Must(p => p is "Practice" or "Official");
        RuleFor(x => x.SubjectId).NotEmpty();
        RuleFor(x => x.SemesterId).NotEmpty();
        RuleFor(x => x.ExamTypeId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(250);
        RuleFor(x => x.DurationMinutes).InclusiveBetween(1, 1440);
        RuleFor(x => x.PassScore).InclusiveBetween(0m, 9999.99m).Must(x => decimal.Round(x, 2) == x);
        RuleFor(x => x.ScoringPolicy).IsInEnum();
        RuleFor(x => x.CameraUnavailablePolicy).IsInEnum();
    }
}

public sealed class ExamPaperRequestModelValidator : AbstractValidator<ExamPaperRequestModel>
{
    public ExamPaperRequestModelValidator()
    {
        RuleFor(x => x.PaperCode).NotEmpty().MaximumLength(40);
        RuleFor(x => x.Scenario).MaximumLength(50000);
        RuleFor(x => x.Instructions).MaximumLength(10000);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(250);
    }
}

public sealed class ExamQuestionSelectionModelValidator : AbstractValidator<ExamQuestionSelectionModel>
{
    public ExamQuestionSelectionModelValidator()
    {
        RuleFor(x => x.QuestionId).NotEmpty();
        RuleFor(x => x.MaxScore).Must(x => !x.HasValue || (x > 0 && x <= 9999.99m && decimal.Round(x.Value, 2) == x.Value));
    }
}

public sealed class SetExamQuestionsRequestModelValidator : AbstractValidator<SetExamQuestionsRequestModel>
{
    public SetExamQuestionsRequestModelValidator()
    {
        RuleFor(x => x.Questions).NotNull().Must(x => x is null || x.Count <= 100).WithMessage("Provide at most 100 questions.").Must(x => x is null || (x.All(q => q is not null) && x.Select(q => q.QuestionId).Distinct().Count() == x.Count)).WithMessage("Question IDs must be unique and entries must not be null.");
        RuleForEach(x => x.Questions).NotNull().SetValidator(new ExamQuestionSelectionModelValidator());
    }
}
