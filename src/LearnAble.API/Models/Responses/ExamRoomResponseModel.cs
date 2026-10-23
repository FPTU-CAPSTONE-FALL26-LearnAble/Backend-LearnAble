using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.API.Models.ResponseModel;
public sealed record ExamRoomResponseModel(Guid ExamRoomId, Guid UniversityId, string RoomCode, string Name, string? Building, int? Floor, bool IsActive);
