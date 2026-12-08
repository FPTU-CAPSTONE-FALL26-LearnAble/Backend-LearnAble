using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;
namespace LearnAble.BE.API.Validators;

public sealed class IntegrityReviewSearchValidator : AbstractValidator<IntegrityReviewSearchRequestModel>
{
    public IntegrityReviewSearchValidator()
    {
        RuleFor(query => query.Page).InclusiveBetween(1, 10000);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.StudentKeyword).MaximumLength(200);
        RuleFor(query => query.Status).Must(value => value is null or "PendingReview" or "Dismissed" or "Invalidated");
        RuleFor(query => query.Source).Must(value => value is null or "Manual" or "System");
        RuleFor(query => query.ReasonCode).Must(value => value is null or "APP_SIGNAL_LOST" or "CAMERA_UNAVAILABLE" or "MULTIPLE_PERSONS");
        RuleFor(query => query.IncidentStatus).Must(value => value is null or "Ongoing" or "Recovered" or "EndedWithAttempt");
        RuleFor(query => query.Sort).Must(value => value is "UpdatedDesc" or "FlaggedAsc" or "FlaggedDesc");
        RuleFor(query => query).Must(query => !query.FlaggedFrom.HasValue || !query.FlaggedTo.HasValue || query.FlaggedFrom <= query.FlaggedTo)
            .WithMessage("flaggedFrom must not be later than flaggedTo.");
    }
}
