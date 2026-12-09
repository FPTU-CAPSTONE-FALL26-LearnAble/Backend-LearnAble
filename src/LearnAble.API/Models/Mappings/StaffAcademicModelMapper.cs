using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;
namespace LearnAble.BE.API.Models.Mappings;

public static class StaffAcademicModelMapper
{
    public static UniversityExamPolicyRequest ToServiceDto(this UniversityExamPolicyRequestModel m) => new(m.DefaultDurationMinutes!.Value, m.ShuffleQuestions!.Value,
        m.ShuffleOptions!.Value, m.ScoringPolicy!.Value, m.CameraRequired!.Value, m.CameraUnavailablePolicy!.Value);
    public static SetCurriculumSubjectsRequest ToServiceDto(this SetCurriculumSubjectsRequestModel m) => new(m.SubjectIds);
    public static UpdateStudentAcademicRequest ToServiceDto(this UpdateStudentAcademicRequestModel m) => new(m.MajorId!.Value, m.CurriculumId!.Value, m.IntakeYear);
    public static UniversityExamPolicyResponseModel ToResponseModel(this UniversityExamPolicyDto d) => new(d.UniversityId, d.DefaultDurationMinutes, d.ShuffleQuestions,
        d.ShuffleOptions, d.ScoringPolicy, d.CameraRequired, d.CameraUnavailablePolicy, d.IsConfigured, d.Revision, d.UpdatedBy, d.UpdatedAt);
    public static CurriculumSubjectsResponseModel ToResponseModel(this CurriculumSubjectsDto d) => new(d.CurriculumId, d.Revision,
        d.Subjects.Select(s => new CurriculumSubjectResponseModel(s.SubjectId, s.SubjectCode, s.SubjectNameEn, s.SubjectNameVi, s.IsActive, s.SuggestedSemester)).ToList());
    public static StudentAcademicResponseModel ToResponseModel(this StudentAcademicDto d) => new(d.UserId, d.MajorId, d.CurriculumId, d.IntakeYear, d.AcademicRevision);
}
