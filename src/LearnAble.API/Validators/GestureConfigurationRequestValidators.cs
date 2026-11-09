using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;

namespace LearnAble.BE.API.Validators;

public sealed class GestureConfigurationRequestModelValidator : AbstractValidator<GestureConfigurationRequestModel>
{
    public GestureConfigurationRequestModelValidator()
    {
        RuleFor(model => model.IsEnabled).NotNull();
        RuleFor(model => model.PreferredHand).NotEmpty().MaximumLength(10);
        RuleFor(model => model.ConfidenceThreshold).NotNull().InclusiveBetween(0m, 1m);
        RuleFor(model => model.HoldDurationMs).NotNull().InclusiveBetween(0, 10000);
        RuleFor(model => model.CooldownMs).NotNull().InclusiveBetween(0, 60000);
        RuleFor(model => model.RequireRelease).NotNull();
        RuleFor(model => model.Bindings).NotNull().Must(bindings => bindings is null || bindings.Count <= 256);
        RuleForEach(model => model.Bindings).NotNull().SetValidator(new GestureBindingRequestModelValidator());
    }
}

public sealed class GestureBindingRequestModelValidator : AbstractValidator<GestureBindingRequestModel>
{
    public GestureBindingRequestModelValidator()
    {
        RuleFor(model => model.GestureCode).NotEmpty().MaximumLength(64);
        RuleFor(model => model.ActionCode).NotEmpty().MaximumLength(64);
        RuleFor(model => model.IsEnabled).NotNull();
    }
}
