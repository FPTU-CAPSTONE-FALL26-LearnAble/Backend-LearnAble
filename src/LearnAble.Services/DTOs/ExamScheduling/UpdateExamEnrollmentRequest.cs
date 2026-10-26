using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.Services.DTOs;
public sealed record UpdateExamEnrollmentRequest(int ExtraTimeMinutes = 0, string? AccommodationNotes = null);
