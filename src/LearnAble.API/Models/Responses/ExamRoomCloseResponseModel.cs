using LearnAble.BE.Services.Enums;
namespace LearnAble.BE.API.Models.ResponseModel;
public sealed record ExamRoomCloseResponseModel(Guid ExamScheduleId, ExamScheduleStatus Status, DateTimeOffset ClosedAt);
