namespace LearnAble.BE.Repositories.Queries;
public sealed record ExamSchedulingFilter(
    int Page = 1,
    int PageSize = 20,
    DateTimeOffset? From = null,
    DateTimeOffset? To = null,
    Guid? RoomId = null,
    Guid? ExamSubjectId = null,
    Guid? StudentId = null,
    Guid? LecturerId = null,
    bool PublishedOnly = false
);
