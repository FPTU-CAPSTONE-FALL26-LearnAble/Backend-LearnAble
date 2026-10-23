using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;

public static class StudentProfileModelMapper
{
    public static CreateStudentProfileRequest ToServiceDto(this CreateStudentProfileRequestModel model)
    {
        return new(model.UserId, model.MajorId, model.CurriculumId, model.IntakeYear, model.CurrentSemester);
    }

    public static UpdateStudentProfileRequest ToServiceDto(this UpdateStudentProfileRequestModel model)
    {
        return new(model.CurrentSemester);
    }

    public static StudentProfileQueryParameters ToServiceDto(this StudentProfileQueryRequestModel model)
    {
        return new()
        {
            UserId = model.UserId,
            MajorId = model.MajorId,
            CurriculumId = model.CurriculumId,
            EnrollmentStatus = model.EnrollmentStatus,
            IntakeYear = model.IntakeYear,
            SortBy = model.SortBy,
            PageNumber = model.PageNumber,
            PageSize = model.PageSize
        };
    }

    public static StudentProfileResponseModel ToResponseModel(this StudentProfileDto dto)
    {
        return new()
        {
            UserId = dto.UserId,
            UserRole = dto.UserRole.ToString(),
            VoiceCode = dto.VoiceCode,
            SpeechRate = dto.SpeechRate,
            FontSize = dto.FontSize,
            ZoomPercent = dto.ZoomPercent,
            ContrastTheme = dto.ContrastTheme,
            PreferredInputMethod = dto.PreferredInputMethod,
            AudioFeedbackEnabled = dto.AudioFeedbackEnabled,
            MajorId = dto.MajorId,
            CurriculumId = dto.CurriculumId,
            IntakeYear = dto.IntakeYear,
            CurrentSemester = dto.CurrentSemester,
            EnrollmentStatus = dto.EnrollmentStatus.ToString(),
            CreatedAt = dto.CreatedAt,
            UpdatedAt = dto.UpdatedAt
        };
    }

    public static PagedResponseModel<StudentProfileResponseModel> ToResponseModel(this PagedResult<StudentProfileDto> paged)
    {
        return new()
        {
            Items = paged.Items.Select(sp => sp.ToResponseModel()).ToList(),
            PageNumber = paged.PageNumber,
            PageSize = paged.PageSize,
            TotalCount = paged.TotalCount,
            TotalPages = paged.TotalPages,
            HasPreviousPage = paged.HasPreviousPage,
            HasNextPage = paged.HasNextPage
        };
    }

    public static StudentPreferencesDto ToServiceDto(this StudentPreferencesRequestModel request)
    {
        return new(
            request.VoiceCode,
            request.SpeechRate,
            request.FontSize,
            request.ZoomPercent,
            request.ContrastTheme,
            request.PreferredInputMethod,
            request.AudioFeedbackEnabled
        );
    }

    public static StudentPreferencesResponseModel ToResponseModel(this StudentPreferencesDto preferences)
    {
        return new(
            preferences.VoiceCode,
            preferences.SpeechRate,
            preferences.FontSize,
            preferences.ZoomPercent,
            preferences.ContrastTheme,
            preferences.PreferredInputMethod,
            preferences.AudioFeedbackEnabled
        );
    }
}
