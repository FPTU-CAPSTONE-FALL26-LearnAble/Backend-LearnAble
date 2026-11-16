using FluentValidation;
using LearnAble.BE.API.Models.RequestModel;
namespace LearnAble.BE.API.Validators;

public sealed class MonitoringHeartbeatValidator : AbstractValidator<MonitoringHeartbeatRequestModel>
{
    public MonitoringHeartbeatValidator()
    {
        RuleFor(request => request.ClientSessionId).NotEmpty();
        RuleFor(request => request.SequenceNumber).GreaterThan(0);
        RuleFor(request => request.CameraStatus).Must(status => status is "Recording" or "PermissionDenied" or "DeviceUnavailable" or "Stopped" or "Unknown");
    }
}
