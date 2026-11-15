using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;

namespace LearnAble.BE.API.Validators;

public sealed class ActivityConsentRequestModelValidator : AbstractValidator<ActivityConsentRequestModel>
{
    public ActivityConsentRequestModelValidator()
    {
        RuleFor(request => request.Accepted).Equal(true);
        RuleFor(request => request.PolicyVersion).NotEmpty().MaximumLength(100);
    }
}

public sealed class CreateActivitySessionRequestModelValidator : AbstractValidator<CreateActivitySessionRequestModel>
{
    public CreateActivitySessionRequestModelValidator()
    {
        RuleFor(request => request.ClientSessionId).NotEmpty();
        RuleFor(request => request.ClientStartedAt).NotEmpty();
        RuleFor(request => request.SchemaVersion).Equal(1);
    }
}

public sealed class ActivityBatchRequestModelValidator : AbstractValidator<ActivityBatchRequestModel>
{
    public ActivityBatchRequestModelValidator()
    {
        RuleFor(request => request.SessionId).NotEmpty();
        RuleFor(request => request.Events).NotNull().Must(events => events is { Count: >= 1 and <= 100 });
        RuleForEach(request => request.Events).NotNull().SetValidator(new ActivityEventRequestModelValidator());
    }
}

public sealed class ActivityEventRequestModelValidator : AbstractValidator<ActivityEventRequestModel>
{
    public ActivityEventRequestModelValidator()
    {
        RuleFor(request => request.ClientEventId).NotEmpty();
        RuleFor(request => request.SequenceNumber).InclusiveBetween(1, 1000000000);
        RuleFor(request => request.ClientElapsedMs).InclusiveBetween(0, 604800000);
        RuleFor(request => request.OccurredAt).NotEmpty();
        RuleFor(request => request.EventType).NotEmpty().MaximumLength(60);
    }
}
