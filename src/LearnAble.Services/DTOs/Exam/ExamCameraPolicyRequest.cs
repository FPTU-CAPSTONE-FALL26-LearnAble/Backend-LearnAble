using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.Services.DTOs;
public sealed record ExamCameraPolicyRequest(bool CameraRequired, CameraUnavailablePolicy CameraUnavailablePolicy);
