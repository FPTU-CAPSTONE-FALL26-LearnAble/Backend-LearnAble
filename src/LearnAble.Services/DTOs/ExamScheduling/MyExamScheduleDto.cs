using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Services.DTOs;
public sealed record MyExamScheduleDto(ExamScheduleDto Schedule, string? SeatCode, InvigilatorRole? InvigilatorRole);
