using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Services.DTOs;
public sealed record AddExamEnrollmentsRequest(List<ExamEnrollmentSelection> Students);
