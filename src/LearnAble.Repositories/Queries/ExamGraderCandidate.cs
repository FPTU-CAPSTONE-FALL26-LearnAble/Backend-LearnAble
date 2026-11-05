namespace LearnAble.BE.Repositories.Queries;
public sealed record ExamGraderCandidate(Guid LecturerId, string UserCode, string FullName, Guid? DepartmentId);
