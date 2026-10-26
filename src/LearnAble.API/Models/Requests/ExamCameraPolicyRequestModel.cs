using System.Text.Json.Serialization;
using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.API.Models.RequestModel;
public sealed record ExamCameraPolicyRequestModel([property: JsonRequired] bool CameraRequired, [property: JsonRequired] CameraUnavailablePolicy CameraUnavailablePolicy);
