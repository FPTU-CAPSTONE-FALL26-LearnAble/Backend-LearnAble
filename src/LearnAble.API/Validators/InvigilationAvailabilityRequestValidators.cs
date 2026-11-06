using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;

namespace LearnAble.BE.API.Validators;

public sealed class InvigilationPeriodRequestModelValidator : AbstractValidator<InvigilationPeriodRequestModel>
{
    public InvigilationPeriodRequestModelValidator()
    {
        RuleFor(model => model.SemesterId).NotEmpty(); RuleFor(model => model.Name).NotEmpty().MaximumLength(250);
        RuleFor(model => model.Description).MaximumLength(4000); RuleFor(model => model.ExamFromDate).NotEmpty();
        RuleFor(model => model.ExamToDate).NotEmpty().GreaterThanOrEqualTo(model => model.ExamFromDate);
        RuleFor(model => model.RegistrationOpensAt).NotEmpty(); RuleFor(model => model.RegistrationClosesAt).NotEmpty().GreaterThan(model => model.RegistrationOpensAt);
    }
}
public sealed class InvigilationSlotRequestModelValidator : AbstractValidator<InvigilationSlotRequestModel>
{
    public InvigilationSlotRequestModelValidator()
    {
        RuleFor(model => model.Name).NotEmpty().MaximumLength(250); RuleFor(model => model.StartsAt).NotEmpty(); RuleFor(model => model.EndsAt).NotEmpty().GreaterThan(model => model.StartsAt);
    }
}
public sealed class InvigilationSlotBatchRequestModelValidator : AbstractValidator<InvigilationSlotBatchRequestModel>
{
    public InvigilationSlotBatchRequestModelValidator()
    {
        RuleFor(model => model.Slots).NotNull().Must(slots => slots is { Count: > 0 and <= 500 });
        RuleForEach(model => model.Slots).NotNull().SetValidator(new InvigilationSlotRequestModelValidator());
    }
}
public sealed class LecturerAvailabilityRequestModelValidator : AbstractValidator<LecturerAvailabilityRequestModel>
{
    public LecturerAvailabilityRequestModelValidator()
    {
        RuleFor(model => model.SlotIds).NotNull().Must(ids => ids is { Count: <= 1000 } && !ids.Contains(Guid.Empty) && ids.Distinct().Count() == ids.Count);
    }
}
public sealed class InvigilationQueryRequestModelValidator : AbstractValidator<InvigilationQueryRequestModel>
{
    public InvigilationQueryRequestModelValidator()
    {
        RuleFor(model => model.Page).InclusiveBetween(1, 100000); RuleFor(model => model.PageSize).InclusiveBetween(1, 100);
        RuleFor(model => model.Search).MaximumLength(100); RuleFor(model => model.Status).IsInEnum();
        RuleFor(model => model).Must(model => model.StartsAt.HasValue == model.EndsAt.HasValue);
    }
}
