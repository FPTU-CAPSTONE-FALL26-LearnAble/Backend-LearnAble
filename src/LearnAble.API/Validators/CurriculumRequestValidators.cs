using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;

namespace LearnAble.BE.API.Validators;

public class CreateCurriculumRequestModelValidator : AbstractValidator<CreateCurriculumRequestModel>
{
    public CreateCurriculumRequestModelValidator()
    {
        RuleFor(x => x.MajorId).NotEmpty();
        RuleFor(x => x.CurriculumCode).NotEmpty().MaximumLength(30);
        RuleFor(x => x.CurriculumName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Version).NotEmpty().MaximumLength(20);
        RuleFor(x => x.IntakeYear).InclusiveBetween((short)2000, (short)2100);
        RuleFor(x => x.TotalCredits).GreaterThan((short)0).When(x => x.TotalCredits.HasValue);

        // Mirrors the ck_curriculum_effective_dates check constraint.
        RuleFor(x => x.EffectiveTo)
            .GreaterThan(x => x.EffectiveFrom)
            .When(x => x.EffectiveFrom.HasValue && x.EffectiveTo.HasValue);
    }
}

public class UpdateCurriculumRequestModelValidator : AbstractValidator<UpdateCurriculumRequestModel>
{
    public UpdateCurriculumRequestModelValidator()
    {
        RuleFor(x => x.CurriculumName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Version).NotEmpty().MaximumLength(20);
        RuleFor(x => x.TotalCredits).GreaterThan((short)0).When(x => x.TotalCredits.HasValue);

        RuleFor(x => x.EffectiveTo)
            .GreaterThan(x => x.EffectiveFrom)
            .When(x => x.EffectiveFrom.HasValue && x.EffectiveTo.HasValue);
    }
}
