namespace LearnAble.BE.Services.Mappings;
public static class EnumMapping
{
    public static LearnAble.BE.Services.Enums.ExamEnrollmentStatus ToContract(this LearnAble.BE.Repositories.Enums.ExamEnrollmentStatus value)
    {
        return value switch
        {
            LearnAble.BE.Repositories.Enums.ExamEnrollmentStatus.Registered => LearnAble.BE.Services.Enums.ExamEnrollmentStatus.Registered,
            LearnAble.BE.Repositories.Enums.ExamEnrollmentStatus.Cancelled => LearnAble.BE.Services.Enums.ExamEnrollmentStatus.Cancelled,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Services.Enums.ExamEnrollmentStatus? ToContract(this LearnAble.BE.Repositories.Enums.ExamEnrollmentStatus? value)
    {
        return value.HasValue ? value.Value.ToContract() : null;
    }

    public static LearnAble.BE.Repositories.Enums.ExamEnrollmentStatus ToPersistence(this LearnAble.BE.Services.Enums.ExamEnrollmentStatus value)
    {
        return value switch
        {
            LearnAble.BE.Services.Enums.ExamEnrollmentStatus.Registered => LearnAble.BE.Repositories.Enums.ExamEnrollmentStatus.Registered,
            LearnAble.BE.Services.Enums.ExamEnrollmentStatus.Cancelled => LearnAble.BE.Repositories.Enums.ExamEnrollmentStatus.Cancelled,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Repositories.Enums.ExamEnrollmentStatus? ToPersistence(this LearnAble.BE.Services.Enums.ExamEnrollmentStatus? value)
    {
        return value.HasValue ? value.Value.ToPersistence() : null;
    }

    public static LearnAble.BE.Services.Enums.ExamScoringPolicy ToContract(this LearnAble.BE.Repositories.Enums.ExamScoringPolicy value)
    {
        return value switch
        {
            LearnAble.BE.Repositories.Enums.ExamScoringPolicy.AllOrNothing => LearnAble.BE.Services.Enums.ExamScoringPolicy.AllOrNothing,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Services.Enums.ExamScoringPolicy? ToContract(this LearnAble.BE.Repositories.Enums.ExamScoringPolicy? value)
    {
        return value.HasValue ? value.Value.ToContract() : null;
    }

    public static LearnAble.BE.Repositories.Enums.ExamScoringPolicy ToPersistence(this LearnAble.BE.Services.Enums.ExamScoringPolicy value)
    {
        return value switch
        {
            LearnAble.BE.Services.Enums.ExamScoringPolicy.AllOrNothing => LearnAble.BE.Repositories.Enums.ExamScoringPolicy.AllOrNothing,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Repositories.Enums.ExamScoringPolicy? ToPersistence(this LearnAble.BE.Services.Enums.ExamScoringPolicy? value)
    {
        return value.HasValue ? value.Value.ToPersistence() : null;
    }

    public static LearnAble.BE.Services.Enums.CameraUnavailablePolicy ToContract(this LearnAble.BE.Repositories.Enums.CameraUnavailablePolicy value)
    {
        return value switch
        {
            LearnAble.BE.Repositories.Enums.CameraUnavailablePolicy.Block => LearnAble.BE.Services.Enums.CameraUnavailablePolicy.Block,
            LearnAble.BE.Repositories.Enums.CameraUnavailablePolicy.AllowWithFlag => LearnAble.BE.Services.Enums.CameraUnavailablePolicy.AllowWithFlag,
            LearnAble.BE.Repositories.Enums.CameraUnavailablePolicy.Allow => LearnAble.BE.Services.Enums.CameraUnavailablePolicy.Allow,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Services.Enums.CameraUnavailablePolicy? ToContract(this LearnAble.BE.Repositories.Enums.CameraUnavailablePolicy? value)
    {
        return value.HasValue ? value.Value.ToContract() : null;
    }

    public static LearnAble.BE.Repositories.Enums.CameraUnavailablePolicy ToPersistence(this LearnAble.BE.Services.Enums.CameraUnavailablePolicy value)
    {
        return value switch
        {
            LearnAble.BE.Services.Enums.CameraUnavailablePolicy.Block => LearnAble.BE.Repositories.Enums.CameraUnavailablePolicy.Block,
            LearnAble.BE.Services.Enums.CameraUnavailablePolicy.AllowWithFlag => LearnAble.BE.Repositories.Enums.CameraUnavailablePolicy.AllowWithFlag,
            LearnAble.BE.Services.Enums.CameraUnavailablePolicy.Allow => LearnAble.BE.Repositories.Enums.CameraUnavailablePolicy.Allow,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Repositories.Enums.CameraUnavailablePolicy? ToPersistence(this LearnAble.BE.Services.Enums.CameraUnavailablePolicy? value)
    {
        return value.HasValue ? value.Value.ToPersistence() : null;
    }

    public static LearnAble.BE.Services.Enums.ExamScheduleStatus ToContract(this LearnAble.BE.Repositories.Enums.ExamScheduleStatus value)
    {
        return value switch
        {
            LearnAble.BE.Repositories.Enums.ExamScheduleStatus.Draft => LearnAble.BE.Services.Enums.ExamScheduleStatus.Draft,
            LearnAble.BE.Repositories.Enums.ExamScheduleStatus.Published => LearnAble.BE.Services.Enums.ExamScheduleStatus.Published,
            LearnAble.BE.Repositories.Enums.ExamScheduleStatus.Open => LearnAble.BE.Services.Enums.ExamScheduleStatus.Open,
            LearnAble.BE.Repositories.Enums.ExamScheduleStatus.Closed => LearnAble.BE.Services.Enums.ExamScheduleStatus.Closed,
            LearnAble.BE.Repositories.Enums.ExamScheduleStatus.Cancelled => LearnAble.BE.Services.Enums.ExamScheduleStatus.Cancelled,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Services.Enums.ExamScheduleStatus? ToContract(this LearnAble.BE.Repositories.Enums.ExamScheduleStatus? value)
    {
        return value.HasValue ? value.Value.ToContract() : null;
    }

    public static LearnAble.BE.Repositories.Enums.ExamScheduleStatus ToPersistence(this LearnAble.BE.Services.Enums.ExamScheduleStatus value)
    {
        return value switch
        {
            LearnAble.BE.Services.Enums.ExamScheduleStatus.Draft => LearnAble.BE.Repositories.Enums.ExamScheduleStatus.Draft,
            LearnAble.BE.Services.Enums.ExamScheduleStatus.Published => LearnAble.BE.Repositories.Enums.ExamScheduleStatus.Published,
            LearnAble.BE.Services.Enums.ExamScheduleStatus.Open => LearnAble.BE.Repositories.Enums.ExamScheduleStatus.Open,
            LearnAble.BE.Services.Enums.ExamScheduleStatus.Closed => LearnAble.BE.Repositories.Enums.ExamScheduleStatus.Closed,
            LearnAble.BE.Services.Enums.ExamScheduleStatus.Cancelled => LearnAble.BE.Repositories.Enums.ExamScheduleStatus.Cancelled,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Repositories.Enums.ExamScheduleStatus? ToPersistence(this LearnAble.BE.Services.Enums.ExamScheduleStatus? value)
    {
        return value.HasValue ? value.Value.ToPersistence() : null;
    }

    public static LearnAble.BE.Services.Enums.ContrastTheme ToContract(this LearnAble.BE.Repositories.Enums.ContrastTheme value)
    {
        return value switch
        {
            LearnAble.BE.Repositories.Enums.ContrastTheme.Default => LearnAble.BE.Services.Enums.ContrastTheme.Default,
            LearnAble.BE.Repositories.Enums.ContrastTheme.HighContrast => LearnAble.BE.Services.Enums.ContrastTheme.HighContrast,
            LearnAble.BE.Repositories.Enums.ContrastTheme.Light => LearnAble.BE.Services.Enums.ContrastTheme.Light,
            LearnAble.BE.Repositories.Enums.ContrastTheme.Dark => LearnAble.BE.Services.Enums.ContrastTheme.Dark,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Services.Enums.ContrastTheme? ToContract(this LearnAble.BE.Repositories.Enums.ContrastTheme? value)
    {
        return value.HasValue ? value.Value.ToContract() : null;
    }

    public static LearnAble.BE.Repositories.Enums.ContrastTheme ToPersistence(this LearnAble.BE.Services.Enums.ContrastTheme value)
    {
        return value switch
        {
            LearnAble.BE.Services.Enums.ContrastTheme.Default => LearnAble.BE.Repositories.Enums.ContrastTheme.Default,
            LearnAble.BE.Services.Enums.ContrastTheme.HighContrast => LearnAble.BE.Repositories.Enums.ContrastTheme.HighContrast,
            LearnAble.BE.Services.Enums.ContrastTheme.Light => LearnAble.BE.Repositories.Enums.ContrastTheme.Light,
            LearnAble.BE.Services.Enums.ContrastTheme.Dark => LearnAble.BE.Repositories.Enums.ContrastTheme.Dark,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Repositories.Enums.ContrastTheme? ToPersistence(this LearnAble.BE.Services.Enums.ContrastTheme? value)
    {
        return value.HasValue ? value.Value.ToPersistence() : null;
    }

    public static LearnAble.BE.Services.Enums.Gender ToContract(this LearnAble.BE.Repositories.Enums.Gender value)
    {
        return value switch
        {
            LearnAble.BE.Repositories.Enums.Gender.Male => LearnAble.BE.Services.Enums.Gender.Male,
            LearnAble.BE.Repositories.Enums.Gender.Female => LearnAble.BE.Services.Enums.Gender.Female,
            LearnAble.BE.Repositories.Enums.Gender.Other => LearnAble.BE.Services.Enums.Gender.Other,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Services.Enums.Gender? ToContract(this LearnAble.BE.Repositories.Enums.Gender? value)
    {
        return value.HasValue ? value.Value.ToContract() : null;
    }

    public static LearnAble.BE.Repositories.Enums.Gender ToPersistence(this LearnAble.BE.Services.Enums.Gender value)
    {
        return value switch
        {
            LearnAble.BE.Services.Enums.Gender.Male => LearnAble.BE.Repositories.Enums.Gender.Male,
            LearnAble.BE.Services.Enums.Gender.Female => LearnAble.BE.Repositories.Enums.Gender.Female,
            LearnAble.BE.Services.Enums.Gender.Other => LearnAble.BE.Repositories.Enums.Gender.Other,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Repositories.Enums.Gender? ToPersistence(this LearnAble.BE.Services.Enums.Gender? value)
    {
        return value.HasValue ? value.Value.ToPersistence() : null;
    }

    public static LearnAble.BE.Services.Enums.QuestionSourceType ToContract(this LearnAble.BE.Repositories.Enums.QuestionSourceType value)
    {
        return value switch
        {
            LearnAble.BE.Repositories.Enums.QuestionSourceType.Manual => LearnAble.BE.Services.Enums.QuestionSourceType.Manual,
            LearnAble.BE.Repositories.Enums.QuestionSourceType.Import => LearnAble.BE.Services.Enums.QuestionSourceType.Import,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Services.Enums.QuestionSourceType? ToContract(this LearnAble.BE.Repositories.Enums.QuestionSourceType? value)
    {
        return value.HasValue ? value.Value.ToContract() : null;
    }

    public static LearnAble.BE.Repositories.Enums.QuestionSourceType ToPersistence(this LearnAble.BE.Services.Enums.QuestionSourceType value)
    {
        return value switch
        {
            LearnAble.BE.Services.Enums.QuestionSourceType.Manual => LearnAble.BE.Repositories.Enums.QuestionSourceType.Manual,
            LearnAble.BE.Services.Enums.QuestionSourceType.Import => LearnAble.BE.Repositories.Enums.QuestionSourceType.Import,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Repositories.Enums.QuestionSourceType? ToPersistence(this LearnAble.BE.Services.Enums.QuestionSourceType? value)
    {
        return value.HasValue ? value.Value.ToPersistence() : null;
    }

    public static LearnAble.BE.Services.Enums.InvigilatorRole ToContract(this LearnAble.BE.Repositories.Enums.InvigilatorRole value)
    {
        return value switch
        {
            LearnAble.BE.Repositories.Enums.InvigilatorRole.Chief => LearnAble.BE.Services.Enums.InvigilatorRole.Chief,
            LearnAble.BE.Repositories.Enums.InvigilatorRole.Assistant => LearnAble.BE.Services.Enums.InvigilatorRole.Assistant,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Services.Enums.InvigilatorRole? ToContract(this LearnAble.BE.Repositories.Enums.InvigilatorRole? value)
    {
        return value.HasValue ? value.Value.ToContract() : null;
    }

    public static LearnAble.BE.Repositories.Enums.InvigilatorRole ToPersistence(this LearnAble.BE.Services.Enums.InvigilatorRole value)
    {
        return value switch
        {
            LearnAble.BE.Services.Enums.InvigilatorRole.Chief => LearnAble.BE.Repositories.Enums.InvigilatorRole.Chief,
            LearnAble.BE.Services.Enums.InvigilatorRole.Assistant => LearnAble.BE.Repositories.Enums.InvigilatorRole.Assistant,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Repositories.Enums.InvigilatorRole? ToPersistence(this LearnAble.BE.Services.Enums.InvigilatorRole? value)
    {
        return value.HasValue ? value.Value.ToPersistence() : null;
    }

    public static LearnAble.BE.Services.Enums.MaterialStatus ToContract(this LearnAble.BE.Repositories.Enums.MaterialStatus value)
    {
        return value switch
        {
            LearnAble.BE.Repositories.Enums.MaterialStatus.Draft => LearnAble.BE.Services.Enums.MaterialStatus.Draft,
            LearnAble.BE.Repositories.Enums.MaterialStatus.Published => LearnAble.BE.Services.Enums.MaterialStatus.Published,
            LearnAble.BE.Repositories.Enums.MaterialStatus.Archived => LearnAble.BE.Services.Enums.MaterialStatus.Archived,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Services.Enums.MaterialStatus? ToContract(this LearnAble.BE.Repositories.Enums.MaterialStatus? value)
    {
        return value.HasValue ? value.Value.ToContract() : null;
    }

    public static LearnAble.BE.Repositories.Enums.MaterialStatus ToPersistence(this LearnAble.BE.Services.Enums.MaterialStatus value)
    {
        return value switch
        {
            LearnAble.BE.Services.Enums.MaterialStatus.Draft => LearnAble.BE.Repositories.Enums.MaterialStatus.Draft,
            LearnAble.BE.Services.Enums.MaterialStatus.Published => LearnAble.BE.Repositories.Enums.MaterialStatus.Published,
            LearnAble.BE.Services.Enums.MaterialStatus.Archived => LearnAble.BE.Repositories.Enums.MaterialStatus.Archived,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Repositories.Enums.MaterialStatus? ToPersistence(this LearnAble.BE.Services.Enums.MaterialStatus? value)
    {
        return value.HasValue ? value.Value.ToPersistence() : null;
    }

    public static LearnAble.BE.Services.Enums.OcrStatus ToContract(this LearnAble.BE.Repositories.Enums.OcrStatus value)
    {
        return value switch
        {
            LearnAble.BE.Repositories.Enums.OcrStatus.Pending => LearnAble.BE.Services.Enums.OcrStatus.Pending,
            LearnAble.BE.Repositories.Enums.OcrStatus.Processing => LearnAble.BE.Services.Enums.OcrStatus.Processing,
            LearnAble.BE.Repositories.Enums.OcrStatus.Done => LearnAble.BE.Services.Enums.OcrStatus.Done,
            LearnAble.BE.Repositories.Enums.OcrStatus.Failed => LearnAble.BE.Services.Enums.OcrStatus.Failed,
            LearnAble.BE.Repositories.Enums.OcrStatus.NotRequired => LearnAble.BE.Services.Enums.OcrStatus.NotRequired,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Services.Enums.OcrStatus? ToContract(this LearnAble.BE.Repositories.Enums.OcrStatus? value)
    {
        return value.HasValue ? value.Value.ToContract() : null;
    }

    public static LearnAble.BE.Repositories.Enums.OcrStatus ToPersistence(this LearnAble.BE.Services.Enums.OcrStatus value)
    {
        return value switch
        {
            LearnAble.BE.Services.Enums.OcrStatus.Pending => LearnAble.BE.Repositories.Enums.OcrStatus.Pending,
            LearnAble.BE.Services.Enums.OcrStatus.Processing => LearnAble.BE.Repositories.Enums.OcrStatus.Processing,
            LearnAble.BE.Services.Enums.OcrStatus.Done => LearnAble.BE.Repositories.Enums.OcrStatus.Done,
            LearnAble.BE.Services.Enums.OcrStatus.Failed => LearnAble.BE.Repositories.Enums.OcrStatus.Failed,
            LearnAble.BE.Services.Enums.OcrStatus.NotRequired => LearnAble.BE.Repositories.Enums.OcrStatus.NotRequired,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Repositories.Enums.OcrStatus? ToPersistence(this LearnAble.BE.Services.Enums.OcrStatus? value)
    {
        return value.HasValue ? value.Value.ToPersistence() : null;
    }

    public static LearnAble.BE.Services.Enums.IndexingStatus ToContract(this LearnAble.BE.Repositories.Enums.IndexingStatus value)
    {
        return value switch
        {
            LearnAble.BE.Repositories.Enums.IndexingStatus.Pending => LearnAble.BE.Services.Enums.IndexingStatus.Pending,
            LearnAble.BE.Repositories.Enums.IndexingStatus.Processing => LearnAble.BE.Services.Enums.IndexingStatus.Processing,
            LearnAble.BE.Repositories.Enums.IndexingStatus.Completed => LearnAble.BE.Services.Enums.IndexingStatus.Completed,
            LearnAble.BE.Repositories.Enums.IndexingStatus.Failed => LearnAble.BE.Services.Enums.IndexingStatus.Failed,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Services.Enums.IndexingStatus? ToContract(this LearnAble.BE.Repositories.Enums.IndexingStatus? value)
    {
        return value.HasValue ? value.Value.ToContract() : null;
    }

    public static LearnAble.BE.Repositories.Enums.IndexingStatus ToPersistence(this LearnAble.BE.Services.Enums.IndexingStatus value)
    {
        return value switch
        {
            LearnAble.BE.Services.Enums.IndexingStatus.Pending => LearnAble.BE.Repositories.Enums.IndexingStatus.Pending,
            LearnAble.BE.Services.Enums.IndexingStatus.Processing => LearnAble.BE.Repositories.Enums.IndexingStatus.Processing,
            LearnAble.BE.Services.Enums.IndexingStatus.Completed => LearnAble.BE.Repositories.Enums.IndexingStatus.Completed,
            LearnAble.BE.Services.Enums.IndexingStatus.Failed => LearnAble.BE.Repositories.Enums.IndexingStatus.Failed,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Repositories.Enums.IndexingStatus? ToPersistence(this LearnAble.BE.Services.Enums.IndexingStatus? value)
    {
        return value.HasValue ? value.Value.ToPersistence() : null;
    }

    public static LearnAble.BE.Services.Enums.PreferredInputMethod ToContract(this LearnAble.BE.Repositories.Enums.PreferredInputMethod value)
    {
        return value switch
        {
            LearnAble.BE.Repositories.Enums.PreferredInputMethod.Keyboard => LearnAble.BE.Services.Enums.PreferredInputMethod.Keyboard,
            LearnAble.BE.Repositories.Enums.PreferredInputMethod.Voice => LearnAble.BE.Services.Enums.PreferredInputMethod.Voice,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Services.Enums.PreferredInputMethod? ToContract(this LearnAble.BE.Repositories.Enums.PreferredInputMethod? value)
    {
        return value.HasValue ? value.Value.ToContract() : null;
    }

    public static LearnAble.BE.Repositories.Enums.PreferredInputMethod ToPersistence(this LearnAble.BE.Services.Enums.PreferredInputMethod value)
    {
        return value switch
        {
            LearnAble.BE.Services.Enums.PreferredInputMethod.Keyboard => LearnAble.BE.Repositories.Enums.PreferredInputMethod.Keyboard,
            LearnAble.BE.Services.Enums.PreferredInputMethod.Voice => LearnAble.BE.Repositories.Enums.PreferredInputMethod.Voice,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Repositories.Enums.PreferredInputMethod? ToPersistence(this LearnAble.BE.Services.Enums.PreferredInputMethod? value)
    {
        return value.HasValue ? value.Value.ToPersistence() : null;
    }

    public static LearnAble.BE.Services.Enums.QuestionDifficulty ToContract(this LearnAble.BE.Repositories.Enums.QuestionDifficulty value)
    {
        return value switch
        {
            LearnAble.BE.Repositories.Enums.QuestionDifficulty.Easy => LearnAble.BE.Services.Enums.QuestionDifficulty.Easy,
            LearnAble.BE.Repositories.Enums.QuestionDifficulty.Medium => LearnAble.BE.Services.Enums.QuestionDifficulty.Medium,
            LearnAble.BE.Repositories.Enums.QuestionDifficulty.Hard => LearnAble.BE.Services.Enums.QuestionDifficulty.Hard,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Services.Enums.QuestionDifficulty? ToContract(this LearnAble.BE.Repositories.Enums.QuestionDifficulty? value)
    {
        return value.HasValue ? value.Value.ToContract() : null;
    }

    public static LearnAble.BE.Repositories.Enums.QuestionDifficulty ToPersistence(this LearnAble.BE.Services.Enums.QuestionDifficulty value)
    {
        return value switch
        {
            LearnAble.BE.Services.Enums.QuestionDifficulty.Easy => LearnAble.BE.Repositories.Enums.QuestionDifficulty.Easy,
            LearnAble.BE.Services.Enums.QuestionDifficulty.Medium => LearnAble.BE.Repositories.Enums.QuestionDifficulty.Medium,
            LearnAble.BE.Services.Enums.QuestionDifficulty.Hard => LearnAble.BE.Repositories.Enums.QuestionDifficulty.Hard,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Repositories.Enums.QuestionDifficulty? ToPersistence(this LearnAble.BE.Services.Enums.QuestionDifficulty? value)
    {
        return value.HasValue ? value.Value.ToPersistence() : null;
    }

    public static LearnAble.BE.Services.Enums.UserStatus ToContract(this LearnAble.BE.Repositories.Enums.UserStatus value)
    {
        return value switch
        {
            LearnAble.BE.Repositories.Enums.UserStatus.Active => LearnAble.BE.Services.Enums.UserStatus.Active,
            LearnAble.BE.Repositories.Enums.UserStatus.Inactive => LearnAble.BE.Services.Enums.UserStatus.Inactive,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Services.Enums.UserStatus? ToContract(this LearnAble.BE.Repositories.Enums.UserStatus? value)
    {
        return value.HasValue ? value.Value.ToContract() : null;
    }

    public static LearnAble.BE.Repositories.Enums.UserStatus ToPersistence(this LearnAble.BE.Services.Enums.UserStatus value)
    {
        return value switch
        {
            LearnAble.BE.Services.Enums.UserStatus.Active => LearnAble.BE.Repositories.Enums.UserStatus.Active,
            LearnAble.BE.Services.Enums.UserStatus.Inactive => LearnAble.BE.Repositories.Enums.UserStatus.Inactive,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Repositories.Enums.UserStatus? ToPersistence(this LearnAble.BE.Services.Enums.UserStatus? value)
    {
        return value.HasValue ? value.Value.ToPersistence() : null;
    }

    public static LearnAble.BE.Services.Enums.MaterialType ToContract(this LearnAble.BE.Repositories.Enums.MaterialType value)
    {
        return value switch
        {
            LearnAble.BE.Repositories.Enums.MaterialType.PDF => LearnAble.BE.Services.Enums.MaterialType.PDF,
            LearnAble.BE.Repositories.Enums.MaterialType.DOCX => LearnAble.BE.Services.Enums.MaterialType.DOCX,
            LearnAble.BE.Repositories.Enums.MaterialType.IMAGE => LearnAble.BE.Services.Enums.MaterialType.IMAGE,
            LearnAble.BE.Repositories.Enums.MaterialType.TEXT => LearnAble.BE.Services.Enums.MaterialType.TEXT,
            LearnAble.BE.Repositories.Enums.MaterialType.AUDIO => LearnAble.BE.Services.Enums.MaterialType.AUDIO,
            LearnAble.BE.Repositories.Enums.MaterialType.DOC => LearnAble.BE.Services.Enums.MaterialType.DOC,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Services.Enums.MaterialType? ToContract(this LearnAble.BE.Repositories.Enums.MaterialType? value)
    {
        return value.HasValue ? value.Value.ToContract() : null;
    }

    public static LearnAble.BE.Repositories.Enums.MaterialType ToPersistence(this LearnAble.BE.Services.Enums.MaterialType value)
    {
        return value switch
        {
            LearnAble.BE.Services.Enums.MaterialType.PDF => LearnAble.BE.Repositories.Enums.MaterialType.PDF,
            LearnAble.BE.Services.Enums.MaterialType.DOCX => LearnAble.BE.Repositories.Enums.MaterialType.DOCX,
            LearnAble.BE.Services.Enums.MaterialType.IMAGE => LearnAble.BE.Repositories.Enums.MaterialType.IMAGE,
            LearnAble.BE.Services.Enums.MaterialType.TEXT => LearnAble.BE.Repositories.Enums.MaterialType.TEXT,
            LearnAble.BE.Services.Enums.MaterialType.AUDIO => LearnAble.BE.Repositories.Enums.MaterialType.AUDIO,
            LearnAble.BE.Services.Enums.MaterialType.DOC => LearnAble.BE.Repositories.Enums.MaterialType.DOC,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Repositories.Enums.MaterialType? ToPersistence(this LearnAble.BE.Services.Enums.MaterialType? value)
    {
        return value.HasValue ? value.Value.ToPersistence() : null;
    }

    public static LearnAble.BE.Services.Enums.QuestionStatus ToContract(this LearnAble.BE.Repositories.Enums.QuestionStatus value)
    {
        return value switch
        {
            LearnAble.BE.Repositories.Enums.QuestionStatus.Draft => LearnAble.BE.Services.Enums.QuestionStatus.Draft,
            LearnAble.BE.Repositories.Enums.QuestionStatus.Active => LearnAble.BE.Services.Enums.QuestionStatus.Active,
            LearnAble.BE.Repositories.Enums.QuestionStatus.Archived => LearnAble.BE.Services.Enums.QuestionStatus.Archived,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Services.Enums.QuestionStatus? ToContract(this LearnAble.BE.Repositories.Enums.QuestionStatus? value)
    {
        return value.HasValue ? value.Value.ToContract() : null;
    }

    public static LearnAble.BE.Repositories.Enums.QuestionStatus ToPersistence(this LearnAble.BE.Services.Enums.QuestionStatus value)
    {
        return value switch
        {
            LearnAble.BE.Services.Enums.QuestionStatus.Draft => LearnAble.BE.Repositories.Enums.QuestionStatus.Draft,
            LearnAble.BE.Services.Enums.QuestionStatus.Active => LearnAble.BE.Repositories.Enums.QuestionStatus.Active,
            LearnAble.BE.Services.Enums.QuestionStatus.Archived => LearnAble.BE.Repositories.Enums.QuestionStatus.Archived,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Repositories.Enums.QuestionStatus? ToPersistence(this LearnAble.BE.Services.Enums.QuestionStatus? value)
    {
        return value.HasValue ? value.Value.ToPersistence() : null;
    }

    public static LearnAble.BE.Services.Enums.QuestionType ToContract(this LearnAble.BE.Repositories.Enums.QuestionType value)
    {
        return value switch
        {
            LearnAble.BE.Repositories.Enums.QuestionType.Single => LearnAble.BE.Services.Enums.QuestionType.Single,
            LearnAble.BE.Repositories.Enums.QuestionType.Multiple => LearnAble.BE.Services.Enums.QuestionType.Multiple,
            LearnAble.BE.Repositories.Enums.QuestionType.Essay => LearnAble.BE.Services.Enums.QuestionType.Essay,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Services.Enums.QuestionType? ToContract(this LearnAble.BE.Repositories.Enums.QuestionType? value)
    {
        return value.HasValue ? value.Value.ToContract() : null;
    }

    public static LearnAble.BE.Repositories.Enums.QuestionType ToPersistence(this LearnAble.BE.Services.Enums.QuestionType value)
    {
        return value switch
        {
            LearnAble.BE.Services.Enums.QuestionType.Single => LearnAble.BE.Repositories.Enums.QuestionType.Single,
            LearnAble.BE.Services.Enums.QuestionType.Multiple => LearnAble.BE.Repositories.Enums.QuestionType.Multiple,
            LearnAble.BE.Services.Enums.QuestionType.Essay => LearnAble.BE.Repositories.Enums.QuestionType.Essay,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Repositories.Enums.QuestionType? ToPersistence(this LearnAble.BE.Services.Enums.QuestionType? value)
    {
        return value.HasValue ? value.Value.ToPersistence() : null;
    }

    public static LearnAble.BE.Services.Enums.ExamFeedbackPolicy ToContract(this LearnAble.BE.Repositories.Enums.ExamFeedbackPolicy value)
    {
        return value switch
        {
            LearnAble.BE.Repositories.Enums.ExamFeedbackPolicy.AfterRelease => LearnAble.BE.Services.Enums.ExamFeedbackPolicy.AfterRelease,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Services.Enums.ExamFeedbackPolicy? ToContract(this LearnAble.BE.Repositories.Enums.ExamFeedbackPolicy? value)
    {
        return value.HasValue ? value.Value.ToContract() : null;
    }

    public static LearnAble.BE.Repositories.Enums.ExamFeedbackPolicy ToPersistence(this LearnAble.BE.Services.Enums.ExamFeedbackPolicy value)
    {
        return value switch
        {
            LearnAble.BE.Services.Enums.ExamFeedbackPolicy.AfterRelease => LearnAble.BE.Repositories.Enums.ExamFeedbackPolicy.AfterRelease,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Repositories.Enums.ExamFeedbackPolicy? ToPersistence(this LearnAble.BE.Services.Enums.ExamFeedbackPolicy? value)
    {
        return value.HasValue ? value.Value.ToPersistence() : null;
    }

    public static LearnAble.BE.Services.Enums.ExamShiftStatus ToContract(this LearnAble.BE.Repositories.Enums.ExamShiftStatus value)
    {
        return value switch
        {
            LearnAble.BE.Repositories.Enums.ExamShiftStatus.Planned => LearnAble.BE.Services.Enums.ExamShiftStatus.Planned,
            LearnAble.BE.Repositories.Enums.ExamShiftStatus.Cancelled => LearnAble.BE.Services.Enums.ExamShiftStatus.Cancelled,
            LearnAble.BE.Repositories.Enums.ExamShiftStatus.Completed => LearnAble.BE.Services.Enums.ExamShiftStatus.Completed,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Services.Enums.ExamShiftStatus? ToContract(this LearnAble.BE.Repositories.Enums.ExamShiftStatus? value)
    {
        return value.HasValue ? value.Value.ToContract() : null;
    }

    public static LearnAble.BE.Repositories.Enums.ExamShiftStatus ToPersistence(this LearnAble.BE.Services.Enums.ExamShiftStatus value)
    {
        return value switch
        {
            LearnAble.BE.Services.Enums.ExamShiftStatus.Planned => LearnAble.BE.Repositories.Enums.ExamShiftStatus.Planned,
            LearnAble.BE.Services.Enums.ExamShiftStatus.Cancelled => LearnAble.BE.Repositories.Enums.ExamShiftStatus.Cancelled,
            LearnAble.BE.Services.Enums.ExamShiftStatus.Completed => LearnAble.BE.Repositories.Enums.ExamShiftStatus.Completed,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Repositories.Enums.ExamShiftStatus? ToPersistence(this LearnAble.BE.Services.Enums.ExamShiftStatus? value)
    {
        return value.HasValue ? value.Value.ToPersistence() : null;
    }

    public static LearnAble.BE.Services.Enums.UniversityStatus ToContract(this LearnAble.BE.Repositories.Enums.UniversityStatus value)
    {
        return value switch
        {
            LearnAble.BE.Repositories.Enums.UniversityStatus.Active => LearnAble.BE.Services.Enums.UniversityStatus.Active,
            LearnAble.BE.Repositories.Enums.UniversityStatus.Inactive => LearnAble.BE.Services.Enums.UniversityStatus.Inactive,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Services.Enums.UniversityStatus? ToContract(this LearnAble.BE.Repositories.Enums.UniversityStatus? value)
    {
        return value.HasValue ? value.Value.ToContract() : null;
    }

    public static LearnAble.BE.Repositories.Enums.UniversityStatus ToPersistence(this LearnAble.BE.Services.Enums.UniversityStatus value)
    {
        return value switch
        {
            LearnAble.BE.Services.Enums.UniversityStatus.Active => LearnAble.BE.Repositories.Enums.UniversityStatus.Active,
            LearnAble.BE.Services.Enums.UniversityStatus.Inactive => LearnAble.BE.Repositories.Enums.UniversityStatus.Inactive,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Repositories.Enums.UniversityStatus? ToPersistence(this LearnAble.BE.Services.Enums.UniversityStatus? value)
    {
        return value.HasValue ? value.Value.ToPersistence() : null;
    }

    public static LearnAble.BE.Services.Enums.ExamSubjectStatus ToContract(this LearnAble.BE.Repositories.Enums.ExamSubjectStatus value)
    {
        return value switch
        {
            LearnAble.BE.Repositories.Enums.ExamSubjectStatus.Draft => LearnAble.BE.Services.Enums.ExamSubjectStatus.Draft,
            LearnAble.BE.Repositories.Enums.ExamSubjectStatus.Ready => LearnAble.BE.Services.Enums.ExamSubjectStatus.Ready,
            LearnAble.BE.Repositories.Enums.ExamSubjectStatus.Archived => LearnAble.BE.Services.Enums.ExamSubjectStatus.Archived,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Services.Enums.ExamSubjectStatus? ToContract(this LearnAble.BE.Repositories.Enums.ExamSubjectStatus? value)
    {
        return value.HasValue ? value.Value.ToContract() : null;
    }

    public static LearnAble.BE.Repositories.Enums.ExamSubjectStatus ToPersistence(this LearnAble.BE.Services.Enums.ExamSubjectStatus value)
    {
        return value switch
        {
            LearnAble.BE.Services.Enums.ExamSubjectStatus.Draft => LearnAble.BE.Repositories.Enums.ExamSubjectStatus.Draft,
            LearnAble.BE.Services.Enums.ExamSubjectStatus.Ready => LearnAble.BE.Repositories.Enums.ExamSubjectStatus.Ready,
            LearnAble.BE.Services.Enums.ExamSubjectStatus.Archived => LearnAble.BE.Repositories.Enums.ExamSubjectStatus.Archived,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Repositories.Enums.ExamSubjectStatus? ToPersistence(this LearnAble.BE.Services.Enums.ExamSubjectStatus? value)
    {
        return value.HasValue ? value.Value.ToPersistence() : null;
    }

    public static LearnAble.BE.Services.Enums.SemesterStatus ToContract(this LearnAble.BE.Repositories.Enums.SemesterStatus value)
    {
        return value switch
        {
            LearnAble.BE.Repositories.Enums.SemesterStatus.Planned => LearnAble.BE.Services.Enums.SemesterStatus.Planned,
            LearnAble.BE.Repositories.Enums.SemesterStatus.Ongoing => LearnAble.BE.Services.Enums.SemesterStatus.Ongoing,
            LearnAble.BE.Repositories.Enums.SemesterStatus.Closed => LearnAble.BE.Services.Enums.SemesterStatus.Closed,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Services.Enums.SemesterStatus? ToContract(this LearnAble.BE.Repositories.Enums.SemesterStatus? value)
    {
        return value.HasValue ? value.Value.ToContract() : null;
    }

    public static LearnAble.BE.Repositories.Enums.SemesterStatus ToPersistence(this LearnAble.BE.Services.Enums.SemesterStatus value)
    {
        return value switch
        {
            LearnAble.BE.Services.Enums.SemesterStatus.Planned => LearnAble.BE.Repositories.Enums.SemesterStatus.Planned,
            LearnAble.BE.Services.Enums.SemesterStatus.Ongoing => LearnAble.BE.Repositories.Enums.SemesterStatus.Ongoing,
            LearnAble.BE.Services.Enums.SemesterStatus.Closed => LearnAble.BE.Repositories.Enums.SemesterStatus.Closed,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Repositories.Enums.SemesterStatus? ToPersistence(this LearnAble.BE.Services.Enums.SemesterStatus? value)
    {
        return value.HasValue ? value.Value.ToPersistence() : null;
    }

    public static LearnAble.BE.Services.Enums.ExamPaperStatus ToContract(this LearnAble.BE.Repositories.Enums.ExamPaperStatus value)
    {
        return value switch
        {
            LearnAble.BE.Repositories.Enums.ExamPaperStatus.Draft => LearnAble.BE.Services.Enums.ExamPaperStatus.Draft,
            LearnAble.BE.Repositories.Enums.ExamPaperStatus.Published => LearnAble.BE.Services.Enums.ExamPaperStatus.Published,
            LearnAble.BE.Repositories.Enums.ExamPaperStatus.Archived => LearnAble.BE.Services.Enums.ExamPaperStatus.Archived,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Services.Enums.ExamPaperStatus? ToContract(this LearnAble.BE.Repositories.Enums.ExamPaperStatus? value)
    {
        return value.HasValue ? value.Value.ToContract() : null;
    }

    public static LearnAble.BE.Repositories.Enums.ExamPaperStatus ToPersistence(this LearnAble.BE.Services.Enums.ExamPaperStatus value)
    {
        return value switch
        {
            LearnAble.BE.Services.Enums.ExamPaperStatus.Draft => LearnAble.BE.Repositories.Enums.ExamPaperStatus.Draft,
            LearnAble.BE.Services.Enums.ExamPaperStatus.Published => LearnAble.BE.Repositories.Enums.ExamPaperStatus.Published,
            LearnAble.BE.Services.Enums.ExamPaperStatus.Archived => LearnAble.BE.Repositories.Enums.ExamPaperStatus.Archived,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Repositories.Enums.ExamPaperStatus? ToPersistence(this LearnAble.BE.Services.Enums.ExamPaperStatus? value)
    {
        return value.HasValue ? value.Value.ToPersistence() : null;
    }

    public static LearnAble.BE.Services.Enums.EnrollmentStatus ToContract(this LearnAble.BE.Repositories.Enums.EnrollmentStatus value)
    {
        return value switch
        {
            LearnAble.BE.Repositories.Enums.EnrollmentStatus.Studying => LearnAble.BE.Services.Enums.EnrollmentStatus.Studying,
            LearnAble.BE.Repositories.Enums.EnrollmentStatus.Reserved => LearnAble.BE.Services.Enums.EnrollmentStatus.Reserved,
            LearnAble.BE.Repositories.Enums.EnrollmentStatus.Graduated => LearnAble.BE.Services.Enums.EnrollmentStatus.Graduated,
            LearnAble.BE.Repositories.Enums.EnrollmentStatus.DroppedOut => LearnAble.BE.Services.Enums.EnrollmentStatus.DroppedOut,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Services.Enums.EnrollmentStatus? ToContract(this LearnAble.BE.Repositories.Enums.EnrollmentStatus? value)
    {
        return value.HasValue ? value.Value.ToContract() : null;
    }

    public static LearnAble.BE.Repositories.Enums.EnrollmentStatus ToPersistence(this LearnAble.BE.Services.Enums.EnrollmentStatus value)
    {
        return value switch
        {
            LearnAble.BE.Services.Enums.EnrollmentStatus.Studying => LearnAble.BE.Repositories.Enums.EnrollmentStatus.Studying,
            LearnAble.BE.Services.Enums.EnrollmentStatus.Reserved => LearnAble.BE.Repositories.Enums.EnrollmentStatus.Reserved,
            LearnAble.BE.Services.Enums.EnrollmentStatus.Graduated => LearnAble.BE.Repositories.Enums.EnrollmentStatus.Graduated,
            LearnAble.BE.Services.Enums.EnrollmentStatus.DroppedOut => LearnAble.BE.Repositories.Enums.EnrollmentStatus.DroppedOut,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Repositories.Enums.EnrollmentStatus? ToPersistence(this LearnAble.BE.Services.Enums.EnrollmentStatus? value)
    {
        return value.HasValue ? value.Value.ToPersistence() : null;
    }

    public static LearnAble.BE.Services.Enums.CurriculumStatus ToContract(this LearnAble.BE.Repositories.Enums.CurriculumStatus value)
    {
        return value switch
        {
            LearnAble.BE.Repositories.Enums.CurriculumStatus.Draft => LearnAble.BE.Services.Enums.CurriculumStatus.Draft,
            LearnAble.BE.Repositories.Enums.CurriculumStatus.Active => LearnAble.BE.Services.Enums.CurriculumStatus.Active,
            LearnAble.BE.Repositories.Enums.CurriculumStatus.Archived => LearnAble.BE.Services.Enums.CurriculumStatus.Archived,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Services.Enums.CurriculumStatus? ToContract(this LearnAble.BE.Repositories.Enums.CurriculumStatus? value)
    {
        return value.HasValue ? value.Value.ToContract() : null;
    }

    public static LearnAble.BE.Repositories.Enums.CurriculumStatus ToPersistence(this LearnAble.BE.Services.Enums.CurriculumStatus value)
    {
        return value switch
        {
            LearnAble.BE.Services.Enums.CurriculumStatus.Draft => LearnAble.BE.Repositories.Enums.CurriculumStatus.Draft,
            LearnAble.BE.Services.Enums.CurriculumStatus.Active => LearnAble.BE.Repositories.Enums.CurriculumStatus.Active,
            LearnAble.BE.Services.Enums.CurriculumStatus.Archived => LearnAble.BE.Repositories.Enums.CurriculumStatus.Archived,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Repositories.Enums.CurriculumStatus? ToPersistence(this LearnAble.BE.Services.Enums.CurriculumStatus? value)
    {
        return value.HasValue ? value.Value.ToPersistence() : null;
    }

    public static LearnAble.BE.Services.Enums.InvigilatorAssignmentStatus ToContract(this LearnAble.BE.Repositories.Enums.InvigilatorAssignmentStatus value)
    {
        return value switch
        {
            LearnAble.BE.Repositories.Enums.InvigilatorAssignmentStatus.Assigned => LearnAble.BE.Services.Enums.InvigilatorAssignmentStatus.Assigned,
            LearnAble.BE.Repositories.Enums.InvigilatorAssignmentStatus.Cancelled => LearnAble.BE.Services.Enums.InvigilatorAssignmentStatus.Cancelled,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Services.Enums.InvigilatorAssignmentStatus? ToContract(this LearnAble.BE.Repositories.Enums.InvigilatorAssignmentStatus? value)
    {
        return value.HasValue ? value.Value.ToContract() : null;
    }

    public static LearnAble.BE.Repositories.Enums.InvigilatorAssignmentStatus ToPersistence(this LearnAble.BE.Services.Enums.InvigilatorAssignmentStatus value)
    {
        return value switch
        {
            LearnAble.BE.Services.Enums.InvigilatorAssignmentStatus.Assigned => LearnAble.BE.Repositories.Enums.InvigilatorAssignmentStatus.Assigned,
            LearnAble.BE.Services.Enums.InvigilatorAssignmentStatus.Cancelled => LearnAble.BE.Repositories.Enums.InvigilatorAssignmentStatus.Cancelled,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Repositories.Enums.InvigilatorAssignmentStatus? ToPersistence(this LearnAble.BE.Services.Enums.InvigilatorAssignmentStatus? value)
    {
        return value.HasValue ? value.Value.ToPersistence() : null;
    }

    public static LearnAble.BE.Services.Enums.UserRole ToContract(this LearnAble.BE.Repositories.Enums.UserRole value)
    {
        return value switch
        {
            LearnAble.BE.Repositories.Enums.UserRole.Student => LearnAble.BE.Services.Enums.UserRole.Student,
            LearnAble.BE.Repositories.Enums.UserRole.Lecturer => LearnAble.BE.Services.Enums.UserRole.Lecturer,
            LearnAble.BE.Repositories.Enums.UserRole.Examiner => LearnAble.BE.Services.Enums.UserRole.Examiner,
            LearnAble.BE.Repositories.Enums.UserRole.Admin => LearnAble.BE.Services.Enums.UserRole.Admin,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Services.Enums.UserRole? ToContract(this LearnAble.BE.Repositories.Enums.UserRole? value)
    {
        return value.HasValue ? value.Value.ToContract() : null;
    }

    public static LearnAble.BE.Repositories.Enums.UserRole ToPersistence(this LearnAble.BE.Services.Enums.UserRole value)
    {
        return value switch
        {
            LearnAble.BE.Services.Enums.UserRole.Student => LearnAble.BE.Repositories.Enums.UserRole.Student,
            LearnAble.BE.Services.Enums.UserRole.Lecturer => LearnAble.BE.Repositories.Enums.UserRole.Lecturer,
            LearnAble.BE.Services.Enums.UserRole.Examiner => LearnAble.BE.Repositories.Enums.UserRole.Examiner,
            LearnAble.BE.Services.Enums.UserRole.Admin => LearnAble.BE.Repositories.Enums.UserRole.Admin,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Repositories.Enums.UserRole? ToPersistence(this LearnAble.BE.Services.Enums.UserRole? value)
    {
        return value.HasValue ? value.Value.ToPersistence() : null;
    }

    public static LearnAble.BE.Services.Enums.ExamAttendanceStatus ToContract(this LearnAble.BE.Repositories.Enums.ExamAttendanceStatus value)
    {
        return value switch
        {
            LearnAble.BE.Repositories.Enums.ExamAttendanceStatus.NotCheckedIn => LearnAble.BE.Services.Enums.ExamAttendanceStatus.NotCheckedIn,
            LearnAble.BE.Repositories.Enums.ExamAttendanceStatus.Present => LearnAble.BE.Services.Enums.ExamAttendanceStatus.Present,
            LearnAble.BE.Repositories.Enums.ExamAttendanceStatus.Absent => LearnAble.BE.Services.Enums.ExamAttendanceStatus.Absent,
            LearnAble.BE.Repositories.Enums.ExamAttendanceStatus.CheckedOut => LearnAble.BE.Services.Enums.ExamAttendanceStatus.CheckedOut,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Services.Enums.ExamAttendanceStatus? ToContract(this LearnAble.BE.Repositories.Enums.ExamAttendanceStatus? value)
    {
        return value.HasValue ? value.Value.ToContract() : null;
    }

    public static LearnAble.BE.Repositories.Enums.ExamAttendanceStatus ToPersistence(this LearnAble.BE.Services.Enums.ExamAttendanceStatus value)
    {
        return value switch
        {
            LearnAble.BE.Services.Enums.ExamAttendanceStatus.NotCheckedIn => LearnAble.BE.Repositories.Enums.ExamAttendanceStatus.NotCheckedIn,
            LearnAble.BE.Services.Enums.ExamAttendanceStatus.Present => LearnAble.BE.Repositories.Enums.ExamAttendanceStatus.Present,
            LearnAble.BE.Services.Enums.ExamAttendanceStatus.Absent => LearnAble.BE.Repositories.Enums.ExamAttendanceStatus.Absent,
            LearnAble.BE.Services.Enums.ExamAttendanceStatus.CheckedOut => LearnAble.BE.Repositories.Enums.ExamAttendanceStatus.CheckedOut,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Repositories.Enums.ExamAttendanceStatus? ToPersistence(this LearnAble.BE.Services.Enums.ExamAttendanceStatus? value)
    {
        return value.HasValue ? value.Value.ToPersistence() : null;
    }

    public static LearnAble.BE.Services.Enums.ExamAttemptStatus ToContract(this LearnAble.BE.Repositories.Enums.ExamAttemptStatus value)
    {
        return value switch
        {
            LearnAble.BE.Repositories.Enums.ExamAttemptStatus.Active => LearnAble.BE.Services.Enums.ExamAttemptStatus.Active,
            LearnAble.BE.Repositories.Enums.ExamAttemptStatus.Submitted => LearnAble.BE.Services.Enums.ExamAttemptStatus.Submitted,
            LearnAble.BE.Repositories.Enums.ExamAttemptStatus.Cancelled => LearnAble.BE.Services.Enums.ExamAttemptStatus.Cancelled,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Services.Enums.ExamSubmissionReason ToContract(this LearnAble.BE.Repositories.Enums.ExamSubmissionReason value)
    {
        return value switch
        {
            LearnAble.BE.Repositories.Enums.ExamSubmissionReason.Student => LearnAble.BE.Services.Enums.ExamSubmissionReason.Student,
            LearnAble.BE.Repositories.Enums.ExamSubmissionReason.Deadline => LearnAble.BE.Services.Enums.ExamSubmissionReason.Deadline,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }

    public static LearnAble.BE.Services.Enums.ExamOperationType ToContract(this LearnAble.BE.Repositories.Enums.ExamOperationType value)
    {
        return value switch
        {
            LearnAble.BE.Repositories.Enums.ExamOperationType.SaveAnswer => LearnAble.BE.Services.Enums.ExamOperationType.SaveAnswer,
            LearnAble.BE.Repositories.Enums.ExamOperationType.Submit => LearnAble.BE.Services.Enums.ExamOperationType.Submit,
            _ => throw new LearnAble.BE.Services.Exceptions.InvalidRequestException("Unsupported enum value.")};
    }
}
