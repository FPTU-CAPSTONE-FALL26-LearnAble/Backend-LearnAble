using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;

public static class StudentProfileModelMapper
{
    public static CreateStudentProfileRequest ToServiceDto(this CreateStudentProfileRequestModel model) =>
        new(model.UserId, model.MajorId, model.CurriculumId,
            model.IntakeYear, model.CurrentSemester);

    public static UpdateStudentProfileRequest ToServiceDto(this UpdateStudentProfileRequestModel model) =>
        new(model.CurrentSemester);

    public static StudentProfileQueryParameters ToServiceDto(this StudentProfileQueryRequestModel model) =>
        new()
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

    public static StudentProfileResponseModel ToResponseModel(this StudentProfileDto dto) =>
        new()
        {
            UserId = dto.UserId,
            UserRole = dto.UserRole.ToString(),
            VoiceCode = dto.VoiceCode, SpeechRate = dto.SpeechRate, FontSize = dto.FontSize,
            ZoomPercent = dto.ZoomPercent, ContrastTheme = dto.ContrastTheme,
            PreferredInputMethod = dto.PreferredInputMethod, AudioFeedbackEnabled = dto.AudioFeedbackEnabled,
            MajorId = dto.MajorId,
            CurriculumId = dto.CurriculumId,
            IntakeYear = dto.IntakeYear,
            CurrentSemester = dto.CurrentSemester,
            EnrollmentStatus = dto.EnrollmentStatus.ToString(),
            CreatedAt = dto.CreatedAt,
            UpdatedAt = dto.UpdatedAt
        };

    public static PagedResponseModel<StudentProfileResponseModel> ToResponseModel(this PagedResult<StudentProfileDto> paged) =>
        new()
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
