using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;

namespace LearnAble.BE.API.Validators;

public class CreateLearningMaterialRequestModelValidator : AbstractValidator<CreateLearningMaterialRequestModel>
{
    public CreateLearningMaterialRequestModelValidator()
    {
        RuleFor(x => x.TopicId).NotEmpty();
        RuleFor(x => x.File).NotNull();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(250);
    }
}

public class UpdateLearningMaterialRequestModelValidator : AbstractValidator<UpdateLearningMaterialRequestModel>
{
    public UpdateLearningMaterialRequestModelValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(250);
    }
}
