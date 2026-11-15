using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.Services.Settings;

namespace LearnAble.BE.API.Validators;

public sealed class UploadQuestionImageRequestModelValidator : AbstractValidator<UploadQuestionImageRequestModel>
{
    public UploadQuestionImageRequestModelValidator()
    {
        RuleFor(request => request.File).NotNull().Must(file => file is not null && file.Length is > 0 and <= QuestionImageSettings.MaxFileBytes);
        RuleFor(request => request.Description).NotEmpty().MaximumLength(QuestionImageSettings.MaxDescriptionLength);
    }
}

public sealed class DescribeQuestionImageRequestModelValidator : AbstractValidator<DescribeQuestionImageRequestModel>
{
    public DescribeQuestionImageRequestModelValidator()
    {
        RuleFor(request => request.Description).NotEmpty().MaximumLength(QuestionImageSettings.MaxDescriptionLength);
    }
}

public sealed class OrderQuestionImagesRequestModelValidator : AbstractValidator<OrderQuestionImagesRequestModel>
{
    public OrderQuestionImagesRequestModelValidator()
    {
        RuleFor(request => request.ImageIds).NotNull().Must(ids => ids is { Count: <= QuestionImageSettings.MaxImages } &&
            ids.All(id => id != Guid.Empty) && ids.Distinct().Count() == ids.Count);
    }
}
