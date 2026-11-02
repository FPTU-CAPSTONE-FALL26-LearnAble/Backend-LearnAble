using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.Services.DTOs;
public sealed record ExamRoomOpenDto(Guid ExamScheduleId, ExamScheduleStatus Status, DateTimeOffset OpenedAt, Guid OpenedBy, Guid? ExamPaperId = null);
