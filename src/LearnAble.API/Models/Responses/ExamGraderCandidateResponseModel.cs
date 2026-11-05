namespace LearnAble.BE.API.Models.ResponseModel;
public sealed record ExamGraderCandidateResponseModel(Guid LecturerId, string UserCode, string FullName, Guid? DepartmentId);
