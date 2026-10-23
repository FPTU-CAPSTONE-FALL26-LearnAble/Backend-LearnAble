using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.API.Models.ResponseModel;
public sealed record MyExamScheduleResponseModel(ExamScheduleResponseModel Schedule, string? SeatCode, InvigilatorRole? InvigilatorRole);
