namespace LearnAble.BE.Services.DTOs;
public sealed record ExamCameraDecisionDto(bool CanStartExam, bool ShouldFlag, string ReasonCode);
