using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;
public static class ExamCameraPolicyModelMapper
{
    public static ExamCameraPolicyRequest ToServiceDto(this ExamCameraPolicyRequestModel request)
    {
        return new ExamCameraPolicyRequest(request.CameraRequired, request.CameraUnavailablePolicy);
    }

    public static ExamCameraPolicyResponseModel ToCameraPolicyResponseModel(this ExamSubjectDto dto)
    {
        return new ExamCameraPolicyResponseModel(dto.ExamSubjectId, dto.CameraRequired, dto.CameraUnavailablePolicy, ETagHelper.Create(dto.ExamSubjectId, dto.Revision));
    }
}
