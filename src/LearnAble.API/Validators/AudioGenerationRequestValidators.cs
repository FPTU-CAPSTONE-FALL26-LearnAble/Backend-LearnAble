using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;

namespace LearnAble.BE.API.Validators;

public sealed class AudioGenerationSummaryRequestModelValidator : AbstractValidator<AudioGenerationSummaryRequestModel>
{
    public AudioGenerationSummaryRequestModelValidator()
    {
        RuleFor(request => request.SubjectId).NotEmpty();
        RuleFor(request => request.TopicId).NotEqual(Guid.Empty).When(request => request.TopicId.HasValue);
        RuleFor(request => request.ExamTypeId).NotEqual(Guid.Empty).When(request => request.ExamTypeId.HasValue);
    }
}

public sealed class RetryAudioGenerationRequestModelValidator : AbstractValidator<RetryAudioGenerationRequestModel>
{
    public RetryAudioGenerationRequestModelValidator()
    {
        RuleFor(request => request)
            .Must(request => request.SubjectId.HasValue ^ request.QuestionId.HasValue)
            .WithName("scope")
            .WithMessage("Provide exactly one of subjectId or questionId.");
        RuleFor(request => request.SubjectId).NotEqual(Guid.Empty).When(request => request.SubjectId.HasValue);
        RuleFor(request => request.QuestionId).NotEqual(Guid.Empty).When(request => request.QuestionId.HasValue);
        RuleFor(request => request.TopicId).NotEqual(Guid.Empty).When(request => request.TopicId.HasValue);
        RuleFor(request => request.ExamTypeId).NotEqual(Guid.Empty).When(request => request.ExamTypeId.HasValue);
        RuleFor(request => request)
            .Must(request => !request.QuestionId.HasValue || (!request.TopicId.HasValue && !request.ExamTypeId.HasValue))
            .WithName("scope")
            .WithMessage("topicId and examTypeId only narrow a subject scope.");
    }
}
