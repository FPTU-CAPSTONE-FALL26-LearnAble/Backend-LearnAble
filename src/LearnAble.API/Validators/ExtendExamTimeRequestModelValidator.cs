using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;

namespace LearnAble.BE.API.Validators;

public sealed class ExtendExamTimeRequestModelValidator : AbstractValidator<ExtendExamTimeRequestModel>
{
    public ExtendExamTimeRequestModelValidator()
    {
        RuleFor(model => model.OperationId).NotEmpty();
        RuleFor(model => model.AdditionalMinutes).InclusiveBetween(1, 1440);
        RuleFor(model => model.Reason).NotEmpty().MaximumLength(4000);
    }
}
