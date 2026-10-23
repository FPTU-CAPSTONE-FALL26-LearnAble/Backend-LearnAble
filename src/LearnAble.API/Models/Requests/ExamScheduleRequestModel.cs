using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.API.Models.RequestModel;
public sealed record ExamScheduleRequestModel(Guid ExamSubjectId, Guid ExamShiftId, DateTimeOffset EntryOpensAt, DateTimeOffset EntryClosesAt);
