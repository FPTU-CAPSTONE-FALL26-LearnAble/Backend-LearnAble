using LearnAble.BE.Services.Enums;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.ResponseModel;
public sealed record ExamRoomOpenResponseModel(Guid ExamScheduleId, ExamScheduleStatus Status, DateTimeOffset OpenedAt, Guid OpenedBy, Guid? ExamPaperId);
