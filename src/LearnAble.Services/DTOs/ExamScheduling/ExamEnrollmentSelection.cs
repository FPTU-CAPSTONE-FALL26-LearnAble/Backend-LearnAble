using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.Services.DTOs;
public sealed record ExamEnrollmentSelection(Guid StudentId, int ExtraTimeMinutes = 0, string? AccommodationNotes = null);
