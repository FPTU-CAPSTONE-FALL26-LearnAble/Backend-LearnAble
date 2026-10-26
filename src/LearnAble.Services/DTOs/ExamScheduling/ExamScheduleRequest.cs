using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.Services.DTOs;
public sealed record ExamScheduleRequest(Guid ExamSubjectId, Guid ExamShiftId, DateTimeOffset EntryOpensAt, DateTimeOffset EntryClosesAt);
