using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.Services.DTOs;
public sealed record ExamScheduleValidationDto(bool IsValid, List<string> Errors);
