using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;

namespace LearnAble.BE.API.Validators;
public sealed class SharedExamShiftRequestModelValidator : AbstractValidator<SharedExamShiftRequestModel>
{
    public SharedExamShiftRequestModelValidator()
    {
        RuleFor(r => r.ExamSubjectId).NotEmpty();
        RuleFor(r => r.Name).NotEmpty().MaximumLength(250);
        RuleFor(r => r.RoomIds).NotNull().Must(ids => ids is { Count: > 0 and <= 100 } && ids.All(id => id != Guid.Empty) && ids.Distinct().Count() == ids.Count);
        RuleFor(r => r.EndsAt).GreaterThan(r => r.StartsAt);
        RuleFor(r => r.EntryClosesAt).GreaterThan(r => r.EntryOpensAt);
    }
}

public sealed class ShiftPaperSelectionRequestModelValidator : AbstractValidator<ShiftPaperSelectionRequestModel>
{
    public ShiftPaperSelectionRequestModelValidator() => RuleFor(r => r.OperationId).NotEmpty();
}
