using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.API.Models.RequestModel;
public sealed record ExamShiftRequestModel(Guid ExamRoomId, string Name, DateTimeOffset StartsAt, DateTimeOffset EndsAt);
