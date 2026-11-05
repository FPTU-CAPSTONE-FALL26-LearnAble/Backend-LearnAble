namespace LearnAble.BE.Services.DTOs;

public sealed record AssignExamGraderRequest(Guid LecturerId, string? Note);
public sealed record GradeEssayRequest(decimal Score, string? Feedback);
