using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.API.Models.ResponseModel;
public sealed record ExamConflictResponseModel(string Type, Guid ResourceId, Guid ExamScheduleId, DateTimeOffset StartsAt, DateTimeOffset EndsAt);
