using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Gestures;

public sealed class GestureCatalog : IGestureCatalog
{
    // Contract codes for the custom desktop classifier. Publishing the catalog
    // neither implements recognition nor enables any saved configuration.
    public IReadOnlyList<GestureCodeDto> Gestures { get; } = Array.AsReadOnly(new[]
    {
        new GestureCodeDto("ONE_FINGER", "One finger", "Extend only the index finger; fold the other fingers and thumb."),
        new GestureCodeDto("TWO_FINGERS", "Two fingers", "Extend the index and middle fingers; fold the ring finger, little finger and thumb."),
        new GestureCodeDto("THREE_FINGERS", "Three fingers", "Extend the index, middle and ring fingers; fold the little finger and thumb."),
        new GestureCodeDto("FOUR_FINGERS", "Four fingers", "Extend all four fingers and fold the thumb."),
        new GestureCodeDto("OPEN_PALM", "Open palm", "Extend all five digits with the palm visible."),
        new GestureCodeDto("CLOSED_FIST", "Closed fist", "Fold all fingers and the thumb into a closed fist."),
        new GestureCodeDto("THUMB_UP", "Thumb up", "Extend the thumb upward while folding all four fingers."),
        new GestureCodeDto("THUMB_DOWN", "Thumb down", "Extend the thumb downward while folding all four fingers."),
        new GestureCodeDto("PINCH", "Pinch", "Bring thumb and index fingertips together; fold the other three fingers.")
    });

    public IReadOnlyList<GestureCodeDto> Actions { get; }

    public GestureCatalog(IInputActionCatalog actionCatalog)
    {
        Actions = Array.AsReadOnly(actionCatalog.GestureActions
            .Select(action => new GestureCodeDto(action.Code, action.Name, action.Description)).ToArray());
    }
}
