namespace LearnAble.BE.Services.Mappings;

public static class ExamGradingEnumMapping
{
    public static Enums.ExamGradingStatus ToContract(this Repositories.Enums.ExamGradingStatus status) => status switch
    {
        Repositories.Enums.ExamGradingStatus.Pending => Enums.ExamGradingStatus.Pending,
        Repositories.Enums.ExamGradingStatus.NeedsManual => Enums.ExamGradingStatus.NeedsManual,
        Repositories.Enums.ExamGradingStatus.Complete => Enums.ExamGradingStatus.Complete,
        _ => throw new Exceptions.InvalidRequestException("Unsupported grading status.")
    };
    public static Enums.ExamGradingMethod ToContract(this Repositories.Enums.ExamGradingMethod method) => method switch
    {
        Repositories.Enums.ExamGradingMethod.Automatic => Enums.ExamGradingMethod.Automatic,
        Repositories.Enums.ExamGradingMethod.Manual => Enums.ExamGradingMethod.Manual,
        _ => throw new Exceptions.InvalidRequestException("Unsupported grading method.")
    };
}
