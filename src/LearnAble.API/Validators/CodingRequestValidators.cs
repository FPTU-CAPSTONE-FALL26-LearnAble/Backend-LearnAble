using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;

namespace LearnAble.BE.API.Validators;

public sealed class CodingConfigurationRequestValidator : AbstractValidator<CodingConfigurationRequestModel>
{
    public CodingConfigurationRequestValidator()
    {
        RuleFor(request => request.TestCases).NotNull()
            .Must(cases => cases is { Count: >= 2 and <= 20 } && cases.All(test => test is not null));
    }
}

public sealed class CodingJobRequestValidator : AbstractValidator<CodingJobRequestModel>
{
    public CodingJobRequestValidator()
    {
        RuleFor(request => request.OperationId).NotEmpty();
        RuleFor(request => request.ExpectedRevision).InclusiveBetween(1, ExamAttemptLimits.MaxSafeInteger);
    }
}
