using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.API.Models.RequestModel;
public sealed record ExamSchedulingQueryRequestModel(
    int Page = 1,
    int PageSize = 20,
    DateTimeOffset? From = null,
    DateTimeOffset? To = null,
    Guid? RoomId = null,
    Guid? ExamSubjectId = null
);
