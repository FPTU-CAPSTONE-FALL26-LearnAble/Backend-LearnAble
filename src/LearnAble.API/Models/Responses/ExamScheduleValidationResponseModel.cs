using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.API.Models.ResponseModel;
public sealed record ExamScheduleValidationResponseModel(bool IsValid, List<string> Errors);
