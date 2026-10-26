using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.API.Models.RequestModel;
public sealed record UpdateExamEnrollmentRequestModel(int ExtraTimeMinutes = 0, string? AccommodationNotes = null);
