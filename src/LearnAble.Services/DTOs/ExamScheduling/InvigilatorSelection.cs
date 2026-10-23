using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Services.DTOs;
public sealed record InvigilatorSelection(Guid LecturerId, InvigilatorRole AssignmentRole);
