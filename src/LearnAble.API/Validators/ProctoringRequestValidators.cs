using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;

namespace LearnAble.BE.API.Validators;

public sealed class ProctoringConsentRequestModelValidator : AbstractValidator<ProctoringConsentRequestModel>
{
    public ProctoringConsentRequestModelValidator()
    {
        RuleFor(request => request.Accepted).Equal(true);
        RuleFor(request => request.PolicyVersion).NotEmpty().MaximumLength(100);
    }
}

public sealed class CreateProctoringRecordingRequestModelValidator : AbstractValidator<CreateProctoringRecordingRequestModel>
{
    public CreateProctoringRecordingRequestModelValidator()
    {
        RuleFor(request => request.ClientRecordingId).NotEmpty();
    }
}

public sealed class RegisterProctoringSegmentRequestModelValidator : AbstractValidator<RegisterProctoringSegmentRequestModel>
{
    public RegisterProctoringSegmentRequestModelValidator()
    {
        RuleFor(request => request.SequenceNumber).GreaterThan(0);
        RuleFor(request => request.ContentType).Equal("video/mp4");
        RuleFor(request => request.SizeBytes).GreaterThan(0);
        RuleFor(request => request.Sha256).NotEmpty().Length(64).Must(value => value is not null && value.All(Uri.IsHexDigit));
        RuleFor(request => request.StartedOffsetMs).GreaterThanOrEqualTo(0);
        RuleFor(request => request.DurationMs).GreaterThan(0);
    }
}

public sealed class CompleteProctoringRecordingRequestModelValidator : AbstractValidator<CompleteProctoringRecordingRequestModel>
{
    public CompleteProctoringRecordingRequestModelValidator()
    {
        RuleFor(request => request.LastSequenceNumber).NotNull().GreaterThanOrEqualTo(0);
    }
}
