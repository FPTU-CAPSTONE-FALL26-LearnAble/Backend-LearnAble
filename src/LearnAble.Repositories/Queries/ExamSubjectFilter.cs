using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Queries;

public record ExamSubjectFilter(
    Guid? SubjectId,
    Guid? SemesterId,
    Guid? ExamTypeId,
    string? Search,
    ExamSubjectStatus? Status,
    int PageNumber,
    int PageSize
);
