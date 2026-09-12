using FluentValidation;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Validators;

public class CreateQuestionOptionRequestValidator : AbstractValidator<CreateQuestionOptionRequest>
{
    public CreateQuestionOptionRequestValidator()
    {
        RuleFor(x => x.QuestionId).NotEmpty();
        RuleFor(x => x.Content).NotEmpty();
        RuleFor(x => x.DisplayOrder).GreaterThan((short)0);
    }
}
