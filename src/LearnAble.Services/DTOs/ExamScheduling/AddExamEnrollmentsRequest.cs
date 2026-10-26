using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.Services.DTOs;
public sealed record AddExamEnrollmentsRequest(List<ExamEnrollmentSelection> Students);
