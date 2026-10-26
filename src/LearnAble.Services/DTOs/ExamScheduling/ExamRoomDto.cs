using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.Services.DTOs;
public sealed record ExamRoomDto(Guid ExamRoomId, Guid UniversityId, string RoomCode, string Name, string? Building, int? Floor, bool IsActive);
