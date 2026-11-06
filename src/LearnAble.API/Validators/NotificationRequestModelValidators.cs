using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;

namespace LearnAble.BE.API.Validators;

public sealed class NotificationWriteRequestModelValidator : AbstractValidator<NotificationWriteRequestModel>
{
    public NotificationWriteRequestModelValidator()
    {
        RuleFor(model => model.Title).NotEmpty().MaximumLength(250);
        RuleFor(model => model.Content).NotEmpty().MaximumLength(20000);
        RuleFor(model => model.NotificationType).IsInEnum();
        RuleFor(model => model.ActionUrl).MaximumLength(500);
        RuleFor(model => model.Audience).NotNull().SetValidator(new NotificationAudienceRequestModelValidator());
    }
}
public sealed class NotificationAudienceRequestModelValidator : AbstractValidator<NotificationAudienceRequestModel>
{
    public NotificationAudienceRequestModelValidator()
    {
        RuleFor(model => model.Type).NotNull().IsInEnum();
        RuleFor(model => model.UserIds).Must(ids => ids is null || (ids.Count <= 10000 && !ids.Contains(Guid.Empty) && ids.Distinct().Count() == ids.Count));
        RuleFor(model => model.Roles).Must(roles => roles is null || roles.All(role => Enum.IsDefined(role)) && roles.Distinct().Count() == roles.Count);
    }
}
public sealed class NotificationQueryRequestModelValidator : AbstractValidator<NotificationQueryRequestModel>
{
    public NotificationQueryRequestModelValidator()
    {
        RuleFor(model => model.Page).InclusiveBetween(1, 100000);
        RuleFor(model => model.PageSize).InclusiveBetween(1, 100);
        RuleFor(model => model.Search).MaximumLength(100);
        RuleFor(model => model.Status).IsInEnum();
        RuleFor(model => model.Role).IsInEnum();
    }
}
