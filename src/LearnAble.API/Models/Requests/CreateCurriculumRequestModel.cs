namespace LearnAble.BE.API.Models.RequestModel;

public class CreateCurriculumRequestModel
{
    public Guid MajorId { get; set; }
    public string CurriculumCode { get; set; } = string.Empty;
    public string CurriculumName { get; set; } = string.Empty;
    public string Version { get; set; } = "1.0";
    public short IntakeYear { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public short? TotalCredits { get; set; }
}
