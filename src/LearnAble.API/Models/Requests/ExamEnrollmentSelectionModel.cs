using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.API.Models.RequestModel;
public sealed record ExamEnrollmentSelectionModel(Guid StudentId, int ExtraTimeMinutes = 0, string? AccommodationNotes = null);
