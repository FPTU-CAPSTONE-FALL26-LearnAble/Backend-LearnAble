using LearnAble.BE.Services.DTOs;
namespace LearnAble.BE.Services.Interfaces;
public interface IStaffAcademicService
{
    Task<UniversityExamPolicyDto> GetPolicyAsync(Guid universityId, CancellationToken ct);
    Task<UniversityExamPolicyDto> SetPolicyAsync(Guid universityId, UniversityExamPolicyRequest request, Guid revision, CancellationToken ct);
    Task<CurriculumSubjectsDto> GetSubjectsAsync(Guid curriculumId, CancellationToken ct);
    Task<CurriculumSubjectsDto> SetSubjectsAsync(Guid curriculumId, SetCurriculumSubjectsRequest request, Guid revision, CancellationToken ct);
    Task<StudentAcademicDto> UpdateStudentAsync(Guid userId, UpdateStudentAcademicRequest request, Guid revision, CancellationToken ct);
}
