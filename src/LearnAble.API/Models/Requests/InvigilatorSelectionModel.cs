using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.API.Models.RequestModel;
public sealed record InvigilatorSelectionModel(Guid LecturerId, InvigilatorRole AssignmentRole);
