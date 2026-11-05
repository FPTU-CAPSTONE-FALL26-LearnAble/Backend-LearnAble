using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;

namespace LearnAble.BE.API.Validators;

public sealed class ExamResultQueryRequestModelValidator : AbstractValidator<ExamResultQueryRequestModel>
{
    public ExamResultQueryRequestModelValidator()
    {
        RuleFor(x => x.Page).InclusiveBetween(1, 100000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}
public sealed class AssignExamGraderRequestModelValidator : AbstractValidator<AssignExamGraderRequestModel>
{
    public AssignExamGraderRequestModelValidator()
    {
        RuleFor(x => x.LecturerId).NotEmpty();
        RuleFor(x => x.Note).MaximumLength(4000);
    }
}
public sealed class GradeEssayRequestModelValidator : AbstractValidator<GradeEssayRequestModel>
{
    public GradeEssayRequestModelValidator()
    {
        RuleFor(x => x.Score).NotNull().GreaterThanOrEqualTo(0).Must(score => !score.HasValue || decimal.Round(score.Value, 2) == score.Value);
        RuleFor(x => x.Feedback).MaximumLength(4000);
    }
}

public sealed class ReviewExamResultRequestModelValidator : AbstractValidator<ReviewExamResultRequestModel>
{
    public ReviewExamResultRequestModelValidator()
    {
        RuleFor(x => x.Reviewed).NotNull();
        RuleFor(x => x.Note).MaximumLength(4000);
    }
}
