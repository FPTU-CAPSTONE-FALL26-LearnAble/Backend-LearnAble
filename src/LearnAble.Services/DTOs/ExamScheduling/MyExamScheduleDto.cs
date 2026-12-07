using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.Services.DTOs;
public sealed record MyExamScheduleDto(ExamScheduleDto Schedule, string? SeatCode, InvigilatorRole? InvigilatorRole, bool HasShiftImage = false);
