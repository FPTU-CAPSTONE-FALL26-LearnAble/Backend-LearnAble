using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;
namespace LearnAble.BE.API.Models.Mappings;
public static class ExamGraderCandidateModelMapper
{
    public static PagedResponseModel<ExamGraderCandidateResponseModel> ToResponseModel(this PagedResult<ExamGraderCandidateDto> data) =>
        PagedModelMapper.Map(data, c => new ExamGraderCandidateResponseModel(c.LecturerId, c.UserCode, c.FullName, c.DepartmentId));
}
