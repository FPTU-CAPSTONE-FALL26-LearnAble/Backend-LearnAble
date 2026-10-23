using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Services.DTOs;
public sealed record ExamScheduleRequest(Guid ExamSubjectId, Guid ExamShiftId, DateTimeOffset EntryOpensAt, DateTimeOffset EntryClosesAt);
