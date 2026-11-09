using System.ComponentModel.DataAnnotations;
using LearnAble.BE.Services.Enums;
namespace LearnAble.BE.API.Models.RequestModel;

public sealed class UniversityExamPolicyRequestModel
{
    [Required, Range(1, 1440)] public int? DefaultDurationMinutes { get; set; }
    [Required] public bool? ShuffleQuestions { get; set; }
    [Required] public bool? ShuffleOptions { get; set; }
    [Required] public ExamScoringPolicy? ScoringPolicy { get; set; }
    [Required] public bool? CameraRequired { get; set; }
    [Required] public CameraUnavailablePolicy? CameraUnavailablePolicy { get; set; }
}
public sealed class SetCurriculumSubjectsRequestModel
{
    [Required, MaxLength(1000)] public List<Guid> SubjectIds { get; set; } = null!;
}
public sealed class UpdateStudentAcademicRequestModel
{
    [Required] public Guid MajorId { get; set; }
    [Required] public Guid CurriculumId { get; set; }
    [Required, Range(1900, 2100)] public short IntakeYear { get; set; }
}
