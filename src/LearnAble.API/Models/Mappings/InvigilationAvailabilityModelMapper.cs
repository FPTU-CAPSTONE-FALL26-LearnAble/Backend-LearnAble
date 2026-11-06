using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;

public static class InvigilationAvailabilityModelMapper
{
    public static InvigilationPeriodRequest ToServiceDto(this InvigilationPeriodRequestModel model) => new(model.SemesterId, model.Name, model.Description,
        model.ExamFromDate, model.ExamToDate, model.RegistrationOpensAt, model.RegistrationClosesAt);
    public static InvigilationSlotRequest ToServiceDto(this InvigilationSlotRequestModel model) => new(model.Name, model.StartsAt, model.EndsAt);
    public static InvigilationQuery ToServiceDto(this InvigilationQueryRequestModel model) => new(model.Page, model.PageSize, model.SemesterId,
        model.Status, model.SlotId, model.LecturerId, model.Search, model.StartsAt, model.EndsAt);
    public static InvigilationPeriodResponseModel ToResponseModel(this InvigilationPeriodDto dto) => new(dto.PeriodId, dto.UniversityId, dto.SemesterId,
        dto.Name, dto.Description, dto.ExamFromDate, dto.ExamToDate, dto.RegistrationOpensAt, dto.RegistrationClosesAt, dto.Status, dto.CanRegister,
        dto.CreatedBy, dto.CreatedAt, dto.UpdatedAt, dto.Revision, dto.SlotCount, dto.RegistrationCount);
    public static InvigilationSlotResponseModel ToResponseModel(this InvigilationSlotDto dto) => new(dto.SlotId, dto.PeriodId, dto.Name, dto.StartsAt, dto.EndsAt, dto.Revision);
    public static InvigilationPeriodDetailResponseModel ToResponseModel(this InvigilationPeriodDetailDto dto) => new(dto.Period.ToResponseModel(), dto.Slots.Select(ToResponseModel).ToList(), dto.SelectedSlotIds);
    public static LecturerAvailabilityResponseModel ToResponseModel(this LecturerAvailabilityDto dto) => new(dto.PeriodId, dto.LecturerId, dto.Status,
        dto.CanRegister, dto.SlotIds, dto.Choices.Select(choice => new InvigilationChoiceResponseModel(choice.SlotId, choice.RegisteredAt)).ToList(), dto.Revision);
    public static InvigilationRegistrationResponseModel ToResponseModel(this InvigilationRegistrationDto dto) => new(dto.SlotId, dto.LecturerId, dto.UserCode,
        dto.Name, dto.IsActive, dto.DepartmentId, dto.RegisteredAt);
    public static PagedResponseModel<InvigilationPeriodResponseModel> ToResponseModel(this PagedResult<InvigilationPeriodDto> dto) => PagedModelMapper.Map(dto, ToResponseModel);
    public static PagedResponseModel<InvigilationRegistrationResponseModel> ToResponseModel(this PagedResult<InvigilationRegistrationDto> dto) => PagedModelMapper.Map(dto, ToResponseModel);
}
