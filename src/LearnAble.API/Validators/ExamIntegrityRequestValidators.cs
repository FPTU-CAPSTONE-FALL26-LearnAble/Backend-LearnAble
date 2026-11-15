using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;

namespace LearnAble.BE.API.Validators;

public sealed class ReportExamIntegrityRequestModelValidator : AbstractValidator<ReportExamIntegrityRequestModel>
{
    public ReportExamIntegrityRequestModelValidator()
    {
        RuleFor(request => request.OperationId).NotEmpty();
        RuleFor(request => request.ReportKind).Must(kind => kind is "Suspected" or "Observed");
        RuleFor(request => request.Reason).NotEmpty().MaximumLength(2000);
        RuleFor(request => request.AttemptOffsetMs).GreaterThanOrEqualTo(0).When(request => request.AttemptOffsetMs.HasValue);
    }
}

public sealed class ResolveExamIntegrityRequestModelValidator : AbstractValidator<ResolveExamIntegrityRequestModel>
{
    public ResolveExamIntegrityRequestModelValidator()
    {
        RuleFor(request => request.OperationId).NotEmpty();
        RuleFor(request => request.Decision).Must(decision => decision is "Dismissed" or "Invalidated");
        RuleFor(request => request.Reason).NotEmpty().MaximumLength(2000);
    }
}
