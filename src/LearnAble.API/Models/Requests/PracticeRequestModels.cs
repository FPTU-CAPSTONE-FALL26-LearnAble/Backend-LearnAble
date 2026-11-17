namespace LearnAble.BE.API.Models.RequestModel;
public sealed record CreatePracticeSessionRequestModel(Guid ExamPaperId, string Name, DateTimeOffset OpensAt, DateTimeOffset ClosesAt, int DurationMinutes);
public sealed record PracticeStudentSelectionModel(Guid StudentId, int ExtraTimeMinutes = 0, string? AccommodationNotes = null);
public sealed record SetPracticeStudentsRequestModel(Guid ExpectedRevision, List<PracticeStudentSelectionModel> Students);
public sealed record PracticeTransitionRequestModel(Guid ExpectedRevision, string Action);
public sealed record PracticeReleaseRequestModel(Guid ExpectedRevision, bool ShowAnswers = false);
public sealed record PracticeGradeRequestModel(Guid ExpectedRevision, decimal Score, string? Feedback = null);
