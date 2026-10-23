using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;

namespace LearnAble.BE.API.Validators;
public sealed class ExamRoomRequestModelValidator : AbstractValidator<ExamRoomRequestModel>
{
    public ExamRoomRequestModelValidator()
    {
        RuleFor(x => x.UniversityId).NotEmpty();
        RuleFor(x => x.RoomCode).NotEmpty().MaximumLength(40);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(250);
        RuleFor(x => x.Building).MaximumLength(100);
    }
}

public sealed class RoomSeatRequestModelValidator : AbstractValidator<RoomSeatRequestModel>
{
    public RoomSeatRequestModelValidator()
    {
        RuleFor(x => x.SeatCode).NotEmpty().MaximumLength(40);
        RuleFor(x => x.RowNumber).GreaterThan(0);
        RuleFor(x => x.ColumnNumber).GreaterThan(0);
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}

public sealed class ExamShiftRequestModelValidator : AbstractValidator<ExamShiftRequestModel>
{
    public ExamShiftRequestModelValidator()
    {
        RuleFor(x => x.ExamRoomId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(250);
        RuleFor(x => x.EndsAt).GreaterThan(x => x.StartsAt);
    }
}

public sealed class ExamScheduleRequestModelValidator : AbstractValidator<ExamScheduleRequestModel>
{
    public ExamScheduleRequestModelValidator()
    {
        RuleFor(x => x.ExamSubjectId).NotEmpty();
        RuleFor(x => x.ExamShiftId).NotEmpty();
        RuleFor(x => x.EntryClosesAt).GreaterThan(x => x.EntryOpensAt);
    }
}

public sealed class ExamEnrollmentSelectionModelValidator : AbstractValidator<ExamEnrollmentSelectionModel>
{
    public ExamEnrollmentSelectionModelValidator()
    {
        RuleFor(x => x.StudentId).NotEmpty();
        RuleFor(x => x.ExtraTimeMinutes).InclusiveBetween(0, 1440);
        RuleFor(x => x.AccommodationNotes).MaximumLength(2000);
    }
}

public sealed class AddExamEnrollmentsRequestModelValidator : AbstractValidator<AddExamEnrollmentsRequestModel>
{
    public AddExamEnrollmentsRequestModelValidator()
    {
        RuleFor(x => x.Students).NotNull().Must(x => x is { Count: > 0 and <= 500 }).WithMessage("Provide between 1 and 500 students.");
        RuleForEach(x => x.Students).NotNull().SetValidator(new ExamEnrollmentSelectionModelValidator());
    }
}

public sealed class UpdateExamEnrollmentRequestModelValidator : AbstractValidator<UpdateExamEnrollmentRequestModel>
{
    public UpdateExamEnrollmentRequestModelValidator()
    {
        RuleFor(x => x.ExtraTimeMinutes).InclusiveBetween(0, 1440);
        RuleFor(x => x.AccommodationNotes).MaximumLength(2000);
    }
}

public sealed class InvigilatorSelectionModelValidator : AbstractValidator<InvigilatorSelectionModel>
{
    public InvigilatorSelectionModelValidator()
    {
        RuleFor(x => x.LecturerId).NotEmpty();
        RuleFor(x => x.AssignmentRole).IsInEnum();
    }
}

public sealed class SetInvigilatorsRequestModelValidator : AbstractValidator<SetInvigilatorsRequestModel>
{
    public SetInvigilatorsRequestModelValidator()
    {
        RuleFor(x => x.Invigilators).NotNull().Must(x => x is { Count: <= 50 }).WithMessage("Provide at most 50 invigilators.");
        RuleForEach(x => x.Invigilators).NotNull().SetValidator(new InvigilatorSelectionModelValidator());
    }
}

public sealed class ExamConflictCheckRequestModelValidator : AbstractValidator<ExamConflictCheckRequestModel>
{
    public ExamConflictCheckRequestModelValidator()
    {
        RuleFor(x => x.ExamShiftId).NotEmpty();
        RuleFor(x => x.StudentIds).NotNull().Must(x => x is { Count: <= 500 });
        RuleForEach(x => x.StudentIds).NotEmpty();
        RuleFor(x => x.LecturerIds).NotNull().Must(x => x is { Count: <= 50 });
        RuleForEach(x => x.LecturerIds).NotEmpty();
    }
}

public sealed class ExamSchedulingQueryRequestModelValidator : AbstractValidator<ExamSchedulingQueryRequestModel>
{
    public ExamSchedulingQueryRequestModelValidator()
    {
        RuleFor(x => x.Page).GreaterThan(0);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.To).Must((query, to) => !to.HasValue || !query.From.HasValue || query.From < to).WithMessage("from must be earlier than to.");
    }
}
