using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.Services.Implementations;

namespace LearnAble.BE.API.Validators;

public sealed class StartAssistantRealtimeValidator : AbstractValidator<StartAssistantRealtimeRequestModel>
{
    public StartAssistantRealtimeValidator()
    {
        RuleFor(x => x.Sdp).NotEmpty().MaximumLength(60000);
    }
}

public sealed class StartAssistantConversationValidator : AbstractValidator<StartAssistantConversationRequestModel>
{
    public StartAssistantConversationValidator()
    {
        RuleFor(x => x.CourseId).NotEmpty();
        RuleFor(x => x.MaterialId).NotEqual(Guid.Empty).When(x => x.MaterialId.HasValue);
        RuleFor(x => x.SlideNumber).GreaterThan(0).When(x => x.SlideNumber.HasValue);
        RuleFor(x => x.MaterialId).NotNull().When(x => x.SlideNumber.HasValue);
        RuleFor(x => x.Language).Must(x => x is "vi" or "en");
    }
}
public sealed class AskAssistantValidator : AbstractValidator<AskAssistantRequestModel>
{
    public AskAssistantValidator()
    {
        RuleFor(x => x.Message).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.SearchMode).Must(x => x is "auto" or "course_only" or "web_enabled");
        RuleFor(x => x.PublicSearchQuery).Must(x => x is null || LearningAssistantService.PublicQuery(x));
        RuleFor(x => x.Context!.MaterialId).NotEqual(Guid.Empty).When(x => x.Context?.MaterialId.HasValue == true);
        RuleFor(x => x.Context!.MaterialId).NotNull().When(x => x.Context?.SlideNumber.HasValue == true);
        RuleFor(x => x.Context!.SlideNumber).GreaterThan(0).When(x => x.Context?.SlideNumber.HasValue == true);
    }
}
public sealed class AssistantPageValidator : AbstractValidator<AssistantPageRequestModel>
{
    public AssistantPageValidator()
    {
        RuleFor(x => x.PageNumber).InclusiveBetween(1, 10000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

