using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;

namespace LearnAble.BE.API.Validators;
public sealed class ExamAbsenceRequestModelValidator : AbstractValidator<ExamAbsenceRequestModel>
{
    public ExamAbsenceRequestModelValidator()
    {
        RuleFor(request => request.OperationId).NotEmpty();
        RuleFor(request => request.Note).MaximumLength(500);
    }
}
