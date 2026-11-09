using LearnAble.BE.Services.Enums;
namespace LearnAble.BE.Services.DTOs;
public sealed record ExamRoomCloseDto(Guid ExamScheduleId, ExamScheduleStatus Status, DateTimeOffset ClosedAt);
