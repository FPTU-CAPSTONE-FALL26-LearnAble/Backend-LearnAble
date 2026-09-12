using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;

namespace LearnAble.BE.API.Validators;

public class CreateQuestionRequestModelValidator : AbstractValidator<CreateQuestionRequestModel>
{
    public CreateQuestionRequestModelValidator()
    {
        RuleFor(x => x.TopicId).NotEmpty();
        RuleFor(x => x.Content).NotEmpty();
        RuleFor(x => x.QuestionType).IsInEnum();
        RuleFor(x => x.Difficulty).IsInEnum();
        RuleFor(x => x.SourceType).IsInEnum();
        RuleFor(x => x.DefaultScore).InclusiveBetween(0m, 99.99m);   // numeric(4,2)
    }
}

public class UpdateQuestionRequestModelValidator : AbstractValidator<UpdateQuestionRequestModel>
{
    public UpdateQuestionRequestModelValidator()
    {
        RuleFor(x => x.Content).NotEmpty();
        RuleFor(x => x.QuestionType).IsInEnum();
        RuleFor(x => x.Difficulty).IsInEnum();
        RuleFor(x => x.DefaultScore).InclusiveBetween(0m, 99.99m);
    }
}
