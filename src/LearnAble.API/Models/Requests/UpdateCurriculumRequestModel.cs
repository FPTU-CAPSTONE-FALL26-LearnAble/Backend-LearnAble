namespace LearnAble.BE.API.Models.RequestModel;

public class UpdateCurriculumRequestModel
{
    public string CurriculumName { get; set; } = string.Empty;
    public string Version { get; set; } = "1.0";
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public short? TotalCredits { get; set; }
}
