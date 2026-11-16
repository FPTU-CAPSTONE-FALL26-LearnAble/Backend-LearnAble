using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;
namespace LearnAble.BE.API.Validators;

public sealed class ExamReportRequestValidator : AbstractValidator<ExamReportRequestModel>
{
    public ExamReportRequestValidator()
    {
        RuleFor(model => model.Page).InclusiveBetween(1, 10000);
        RuleFor(model => model.PageSize).InclusiveBetween(1, 100);
        RuleFor(model => model.StudentKeyword).MaximumLength(200);
        RuleFor(model => model.Source).Must(value => value is null or "Manual" or "System");
    }
}
