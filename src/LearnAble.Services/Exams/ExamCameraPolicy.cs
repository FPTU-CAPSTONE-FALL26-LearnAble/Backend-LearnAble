using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.Services.Exams;
public static class ExamCameraPolicy
{
    public static bool RequiresCameraSeat(bool cameraRequired, CameraUnavailablePolicy policy)
    {
        Validate(policy);
        return cameraRequired && policy == CameraUnavailablePolicy.Block;
    }

    // The attempt module must call this with current server-owned exam settings
    // and persist any required flag in the same transaction as starting the attempt.
    public static ExamCameraDecisionDto Evaluate(bool cameraRequired, CameraUnavailablePolicy policy, bool cameraAvailable)
    {
        Validate(policy);
        if (!cameraRequired)
        {
            return new ExamCameraDecisionDto(true, false, "CAMERA_NOT_REQUIRED");
        }

        if (cameraAvailable)
        {
            return new ExamCameraDecisionDto(true, false, "CAMERA_AVAILABLE");
        }

        return policy switch
        {
            CameraUnavailablePolicy.Block => new ExamCameraDecisionDto(false, false, "CAMERA_REQUIRED_UNAVAILABLE"),
            CameraUnavailablePolicy.AllowWithFlag => new ExamCameraDecisionDto(true, true, "CAMERA_UNAVAILABLE_FLAG_REQUIRED"),
            CameraUnavailablePolicy.Allow => new ExamCameraDecisionDto(true, false, "CAMERA_UNAVAILABLE_ALLOWED"),
            _ => throw new InvalidRequestException("Invalid camera unavailable policy.")};
    }

    private static void Validate(CameraUnavailablePolicy policy)
    {
        if (!Enum.IsDefined(policy))
        {
            throw new InvalidRequestException("Invalid camera unavailable policy.");
        }
    }
}
