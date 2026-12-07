using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.API.Models.ResponseModel;
public sealed record MyExamScheduleResponseModel(ExamScheduleResponseModel Schedule, string? SeatCode, InvigilatorRole? InvigilatorRole, bool HasShiftImage = false);
