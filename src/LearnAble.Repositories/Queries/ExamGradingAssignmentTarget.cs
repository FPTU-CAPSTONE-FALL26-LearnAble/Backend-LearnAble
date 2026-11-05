using LearnAble.BE.Repositories.Entities;

namespace LearnAble.BE.Repositories.Queries;

public sealed record ExamGradingAssignmentTarget(Guid AttemptId, ExamGradingAssignment? Assignment, ExamResult? Result);
