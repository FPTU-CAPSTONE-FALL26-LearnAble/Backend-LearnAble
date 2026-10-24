using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.API.Models.ResponseModel;
public sealed record ExamCameraPolicyResponseModel(Guid ExamSubjectId, bool CameraRequired, CameraUnavailablePolicy CameraUnavailablePolicy, string ETag);
