using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface IGestureCatalog
{
    IReadOnlyList<GestureCodeDto> Gestures { get; }
    IReadOnlyList<GestureCodeDto> Actions { get; }
}
