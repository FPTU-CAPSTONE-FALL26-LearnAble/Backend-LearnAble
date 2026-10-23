using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Services.DTOs;
public sealed record SetInvigilatorsRequest(List<InvigilatorSelection> Invigilators);
