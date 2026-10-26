using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.Services.DTOs;
public sealed record SetInvigilatorsRequest(List<InvigilatorSelection> Invigilators);
