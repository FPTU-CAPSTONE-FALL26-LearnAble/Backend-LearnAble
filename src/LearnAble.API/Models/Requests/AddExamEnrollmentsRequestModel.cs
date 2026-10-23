using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.API.Models.RequestModel;
public sealed record AddExamEnrollmentsRequestModel(List<ExamEnrollmentSelectionModel> Students);
