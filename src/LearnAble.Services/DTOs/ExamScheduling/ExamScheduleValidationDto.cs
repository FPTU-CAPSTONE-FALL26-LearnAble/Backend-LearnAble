using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Services.DTOs;
public sealed record ExamScheduleValidationDto(bool IsValid, List<string> Errors);
