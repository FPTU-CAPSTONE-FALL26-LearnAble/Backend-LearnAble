using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Services.DTOs;
public sealed record ExamConflictCheckRequest(Guid ExamShiftId, List<Guid> StudentIds, List<Guid> LecturerIds, Guid? ExcludeScheduleId = null);
