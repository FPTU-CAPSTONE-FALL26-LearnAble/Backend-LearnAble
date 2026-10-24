using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;

namespace LearnAble.BE.API.Validators;
public sealed class ExamRoomStudentQueryRequestModelValidator : AbstractValidator<ExamRoomStudentQueryRequestModel>
{
    public ExamRoomStudentQueryRequestModelValidator()
    {
        RuleFor(x => x.PageNumber).InclusiveBetween(1, 1_000_000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(100);
        RuleFor(x => x.AttendanceStatus).IsInEnum().When(x => x.AttendanceStatus.HasValue);
    }
}
