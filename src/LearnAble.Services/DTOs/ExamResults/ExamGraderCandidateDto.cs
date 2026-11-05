namespace LearnAble.BE.Services.DTOs;
public sealed record ExamGraderCandidateDto(Guid LecturerId, string UserCode, string FullName, Guid? DepartmentId);
