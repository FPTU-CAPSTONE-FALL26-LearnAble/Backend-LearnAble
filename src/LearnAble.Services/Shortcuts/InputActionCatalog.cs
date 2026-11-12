using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Shortcuts;

public sealed class InputActionCatalog : IInputActionCatalog
{
    public IReadOnlyList<InputActionDto> GestureActions { get; } = Array.AsReadOnly(new[]
    {
        new InputActionDto("TOGGLE_OPTION_A", "Toggle option A", "Toggle the first displayed option of the current question; use the attempt option ID after shuffling."),
        new InputActionDto("TOGGLE_OPTION_B", "Toggle option B", "Toggle the second displayed option of the current question; use the attempt option ID after shuffling."),
        new InputActionDto("TOGGLE_OPTION_C", "Toggle option C", "Toggle the third displayed option of the current question; use the attempt option ID after shuffling."),
        new InputActionDto("TOGGLE_OPTION_D", "Toggle option D", "Toggle the fourth displayed option of the current question; use the attempt option ID after shuffling."),
        new InputActionDto("READ_FOCUSED_CONTENT", "Read focused content", "Read the accessible content of the current focus without activating it."),
        new InputActionDto("TOGGLE_AUDIO_PLAYBACK", "Pause or resume audio", "Pause or resume the current audio playback without selecting an answer."),
        new InputActionDto("NEXT_ITEM", "Focus next item", "Move focus to the next available item and announce it; do not activate it."),
        new InputActionDto("PREVIOUS_ITEM", "Focus previous item", "Move focus to the previous available item and announce it; do not activate it."),
        new InputActionDto("ACTIVATE_FOCUSED_ITEM", "Activate focused item", "Activate the available focused control. Submission must use a separate safe confirmation step.")
    });

    public IReadOnlyList<InputActionDto> KeyboardActions { get; }

    public InputActionCatalog()
    {
        KeyboardActions = Array.AsReadOnly(GestureActions.Concat(new[]
        {
            new InputActionDto("NEXT_QUESTION", "Next question", "Move to the next question in the attempt's displayed order."),
            new InputActionDto("PREVIOUS_QUESTION", "Previous question", "Move to the previous question in the attempt's displayed order.")
        }).ToArray());
    }
}
