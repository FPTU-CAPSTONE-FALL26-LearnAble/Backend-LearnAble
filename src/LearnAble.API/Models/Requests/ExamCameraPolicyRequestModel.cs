using System.Text.Json.Serialization;
using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.API.Models.RequestModel;
public sealed record ExamCameraPolicyRequestModel([property: JsonRequired] bool CameraRequired, [property: JsonRequired] CameraUnavailablePolicy CameraUnavailablePolicy);
