using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;

namespace LearnAble.BE.API.Validators;

public sealed class BulkAssignExamGraderRequestModelValidator : AbstractValidator<BulkAssignExamGraderRequestModel>
{
    public BulkAssignExamGraderRequestModelValidator()
    {
        RuleFor(model => model.LecturerId).NotEmpty();
        RuleFor(model => model.Note).MaximumLength(4000);
    }
}
