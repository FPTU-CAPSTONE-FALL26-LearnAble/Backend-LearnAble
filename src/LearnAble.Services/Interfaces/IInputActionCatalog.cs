using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface IInputActionCatalog
{
    IReadOnlyList<InputActionDto> GestureActions { get; }
    IReadOnlyList<InputActionDto> KeyboardActions { get; }
}
