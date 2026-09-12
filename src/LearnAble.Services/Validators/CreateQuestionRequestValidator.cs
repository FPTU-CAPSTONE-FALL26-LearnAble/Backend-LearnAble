using FluentValidation;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Validators;

public class CreateQuestionRequestValidator : AbstractValidator<CreateQuestionRequest>
{
    public CreateQuestionRequestValidator()
    {
        RuleFor(x => x.TopicId).NotEmpty();
        RuleFor(x => x.Content).NotEmpty();
        RuleFor(x => x.QuestionType).IsInEnum();
        RuleFor(x => x.Difficulty).IsInEnum();
        RuleFor(x => x.SourceType).IsInEnum();
        RuleFor(x => x.DefaultScore).InclusiveBetween(0m, 99.99m);
        RuleFor(x => x.CreatedBy).NotEmpty();
        RuleFor(x => x.CreatorRole).IsInEnum();
    }
}
