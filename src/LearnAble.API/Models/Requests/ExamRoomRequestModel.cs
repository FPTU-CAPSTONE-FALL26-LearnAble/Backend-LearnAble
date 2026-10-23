using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.API.Models.RequestModel;
public sealed record ExamRoomRequestModel(Guid UniversityId, string RoomCode, string Name, string? Building = null, int? Floor = null, bool IsActive = true);
