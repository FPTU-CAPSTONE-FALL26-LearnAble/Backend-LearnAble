using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;

namespace LearnAble.BE.API.Validators;
public sealed class ExamCameraPolicyRequestModelValidator : AbstractValidator<ExamCameraPolicyRequestModel>
{
    public ExamCameraPolicyRequestModelValidator()
    {
        RuleFor(x => x.CameraUnavailablePolicy).IsInEnum();
    }
}
