using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;

namespace LearnAble.BE.API.Validators;

public class CreateQuestionOptionRequestModelValidator : AbstractValidator<CreateQuestionOptionRequestModel>
{
    public CreateQuestionOptionRequestModelValidator()
    {
        RuleFor(x => x.QuestionId).NotEmpty();
        RuleFor(x => x.Content).NotEmpty();
        RuleFor(x => x.DisplayOrder).GreaterThan((short)0);
    }
}

public class UpdateQuestionOptionRequestModelValidator : AbstractValidator<UpdateQuestionOptionRequestModel>
{
    public UpdateQuestionOptionRequestModelValidator()
    {
        RuleFor(x => x.Content).NotEmpty();
        RuleFor(x => x.DisplayOrder).GreaterThan((short)0);
    }
}
