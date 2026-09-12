using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;

namespace LearnAble.BE.API.Validators;

public class CreateLearningMaterialRequestModelValidator : AbstractValidator<CreateLearningMaterialRequestModel>
{
    public CreateLearningMaterialRequestModelValidator()
    {
        RuleFor(x => x.TopicId).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(250);
        RuleFor(x => x.MaterialType).IsInEnum();
        RuleFor(x => x.FileUrl).NotEmpty().MaximumLength(500);
        RuleFor(x => x.FileName).NotEmpty().MaximumLength(255);
        RuleFor(x => x.MimeType).MaximumLength(100);
        RuleFor(x => x.FileSizeBytes).GreaterThan(0).When(x => x.FileSizeBytes.HasValue);
        RuleFor(x => x.PageCount).GreaterThan(0).When(x => x.PageCount.HasValue);
    }
}

public class UpdateLearningMaterialRequestModelValidator : AbstractValidator<UpdateLearningMaterialRequestModel>
{
    public UpdateLearningMaterialRequestModelValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(250);
        RuleFor(x => x.MaterialType).IsInEnum();
        RuleFor(x => x.FileUrl).NotEmpty().MaximumLength(500);
        RuleFor(x => x.FileName).NotEmpty().MaximumLength(255);
        RuleFor(x => x.MimeType).MaximumLength(100);
        RuleFor(x => x.FileSizeBytes).GreaterThan(0).When(x => x.FileSizeBytes.HasValue);
        RuleFor(x => x.PageCount).GreaterThan(0).When(x => x.PageCount.HasValue);
    }
}
