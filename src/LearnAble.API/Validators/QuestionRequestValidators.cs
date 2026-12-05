using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;

namespace LearnAble.BE.API.Validators;
public class CreateQuestionRequestModelValidator : AbstractValidator<CreateQuestionRequestModel>
{
    public CreateQuestionRequestModelValidator()
    {
        RuleFor(x => x).Must(x => LearnAble.BE.Services.Questions.EssayAnswerFormats.Valid(x.QuestionType, x.AnswerFormat, x.MaxWords))
            .WithMessage("AnswerFormat is only supported for Essay; choose Text or PlantUml, without MaxWords for PlantUml.");
        RuleFor(x => x.TopicId).NotEmpty();
        RuleFor(x => x.ExamTypeId).NotEmpty();
        RuleFor(x => x.Content).NotEmpty();
        RuleFor(x => x.ReferenceAnswer).MaximumLength(100000);
        RuleFor(x => x.GradingCriteria).MaximumLength(100000);
        RuleFor(x => x.MaxWords).GreaterThan(0).When(x => x.MaxWords.HasValue);
        RuleFor(x => x).Must(x => x.QuestionType == LearnAble.BE.Services.Enums.QuestionType.Essay || (x.ReferenceAnswer is null && x.GradingCriteria is null && x.MaxWords is null)).WithMessage("Essay fields are only supported for Essay questions.");
        RuleFor(x => x.Purpose).IsInEnum();
        RuleFor(x => x.QuestionType).IsInEnum();
        RuleFor(x => x.Difficulty).IsInEnum();
        RuleFor(x => x.DefaultScore).InclusiveBetween(0m, 99.99m); // numeric(4,2)
    }
}

public class UpdateQuestionRequestModelValidator : AbstractValidator<UpdateQuestionRequestModel>
{
    public UpdateQuestionRequestModelValidator()
    {
        RuleFor(x => x).Must(x => LearnAble.BE.Services.Questions.EssayAnswerFormats.Valid(x.QuestionType, x.AnswerFormat, x.MaxWords))
            .WithMessage("AnswerFormat is only supported for Essay; choose Text or PlantUml, without MaxWords for PlantUml.");
        RuleFor(x => x.ExamTypeId).NotEmpty();
        RuleFor(x => x.Content).NotEmpty();
        RuleFor(x => x.ReferenceAnswer).MaximumLength(100000);
        RuleFor(x => x.GradingCriteria).MaximumLength(100000);
        RuleFor(x => x.MaxWords).GreaterThan(0).When(x => x.MaxWords.HasValue);
        RuleFor(x => x).Must(x => x.QuestionType == LearnAble.BE.Services.Enums.QuestionType.Essay || (x.ReferenceAnswer is null && x.GradingCriteria is null && x.MaxWords is null)).WithMessage("Essay fields are only supported for Essay questions.");
        RuleFor(x => x.Purpose).IsInEnum();
        RuleFor(x => x.QuestionType).IsInEnum();
        RuleFor(x => x.Difficulty).IsInEnum();
        RuleFor(x => x.DefaultScore).InclusiveBetween(0m, 99.99m);
    }
}
