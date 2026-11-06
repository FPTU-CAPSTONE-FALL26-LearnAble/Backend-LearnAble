using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;

namespace LearnAble.BE.API.Validators;

public sealed class MarkingCompletionRequestModelValidator : AbstractValidator<MarkingCompletionRequestModel>
{
    public MarkingCompletionRequestModelValidator()
    {
        RuleFor(model => model.Completed).NotNull();
        RuleFor(model => model.Note).MaximumLength(4000);
    }
}
