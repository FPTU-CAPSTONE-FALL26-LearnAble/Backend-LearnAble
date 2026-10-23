using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Services.DTOs;
public sealed record ExamRoomRequest(Guid UniversityId, string RoomCode, string Name, string? Building = null, int? Floor = null, bool IsActive = true);
