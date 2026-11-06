using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;

namespace LearnAble.BE.API.Validators;

public class BulkExamScheduleValidator<T> : AbstractValidator<T> where T : BulkExamScheduleRequestModel
{
    public BulkExamScheduleValidator()
    {
        RuleFor(model => model.RequestId).NotEmpty();
        RuleFor(model => model.ExamSubjectId).NotEmpty();
        RuleFor(model => model.Name).NotEmpty().MaximumLength(250);
        RuleFor(model => model.RoomIds).NotNull().Must(ids => ids is { Count: >= 1 and <= 100 } && !ids.Contains(Guid.Empty) && ids.Distinct().Count() == ids.Count);
        RuleFor(model => model.LecturerIds).NotNull().Must(ids => ids is { Count: >= 1 and <= 500 } && !ids.Contains(Guid.Empty) && ids.Distinct().Count() == ids.Count);
        RuleFor(model => model.Students).NotNull().Must(students => students is { Count: >= 1 and <= 10000 } && students.All(student => student is not null) &&
            students.Select(student => student.StudentId).Distinct().Count() == students.Count);
        RuleForEach(model => model.Students).NotNull().SetValidator(new BulkExamStudentRequestModelValidator());
        RuleFor(model => model.InvigilationSlotId).Must(id => !id.HasValue || id.Value != Guid.Empty);
        RuleFor(model => model.InvigilatorsPerRoom).InclusiveBetween(1, 10);
        RuleFor(model => model.EndsAt).GreaterThan(model => model.StartsAt);
        RuleFor(model => model.EntryOpensAt).GreaterThanOrEqualTo(model => model.StartsAt).LessThan(model => model.EntryClosesAt);
        RuleFor(model => model.EntryClosesAt).LessThanOrEqualTo(model => model.EndsAt);
    }
}

public sealed class BulkExamScheduleRequestModelValidator : BulkExamScheduleValidator<BulkExamScheduleRequestModel>;

public sealed class CreateBulkExamScheduleRequestModelValidator : BulkExamScheduleValidator<CreateBulkExamScheduleRequestModel>
{
    public CreateBulkExamScheduleRequestModelValidator()
    {
        RuleFor(model => model.ExpectedPlanHash).NotEmpty().Matches("^[0-9a-f]{64}$");
    }
}

public sealed class BulkExamStudentRequestModelValidator : AbstractValidator<BulkExamStudentRequestModel>
{
    public BulkExamStudentRequestModelValidator()
    {
        RuleFor(student => student.StudentId).NotEmpty();
        RuleFor(student => student.ExtraTimeMinutes).InclusiveBetween(0, 1440);
        RuleFor(student => student.AccommodationNotes).MaximumLength(2000);
    }
}
