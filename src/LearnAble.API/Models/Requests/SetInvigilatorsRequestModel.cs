using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.API.Models.RequestModel;
public sealed record SetInvigilatorsRequestModel(List<InvigilatorSelectionModel> Invigilators);
