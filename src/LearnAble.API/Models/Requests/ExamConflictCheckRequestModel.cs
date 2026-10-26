using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.API.Models.RequestModel;
public sealed record ExamConflictCheckRequestModel(Guid ExamShiftId, List<Guid> StudentIds, List<Guid> LecturerIds, Guid? ExcludeScheduleId = null);
