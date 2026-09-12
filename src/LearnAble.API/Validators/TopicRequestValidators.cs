using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;

namespace LearnAble.BE.API.Validators;

public class CreateTopicRequestModelValidator : AbstractValidator<CreateTopicRequestModel>
{
    public CreateTopicRequestModelValidator()
    {
        RuleFor(x => x.SubjectId).NotEmpty();
        RuleFor(x => x.TopicCode).MaximumLength(30);
        RuleFor(x => x.TopicName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.DisplayOrder).GreaterThan((short)0);
    }
}

public class UpdateTopicRequestModelValidator : AbstractValidator<UpdateTopicRequestModel>
{
    public UpdateTopicRequestModelValidator()
    {
        RuleFor(x => x.TopicName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.DisplayOrder).GreaterThan((short)0);
    }
}
