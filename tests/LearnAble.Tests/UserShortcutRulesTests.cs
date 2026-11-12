using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Gestures;
using LearnAble.BE.Services.Shortcuts;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class UserShortcutRulesTests
{
    [Theory]
    [InlineData(" alt + shift + keyn ", "Alt+Shift+KeyN")]
    [InlineData("KeyN+Shift+Alt", "Alt+Shift+KeyN")]
    [InlineData("meta+CTRL+alt+shift+digit1", "Ctrl+Alt+Shift+Meta+Digit1")]
    [InlineData("Alt+ArrowRight", "Alt+ArrowRight")]
    public void NormalizationUsesPhysicalKeyCodesAndCanonicalModifierOrder(string input, string expected)
    {
        var result = UserShortcutRules.Normalize(new UserShortcutRequest(" next_question ", input, true), new InputActionCatalog());
        Assert.Equal(expected, result.KeyCombination);
        Assert.Equal("NEXT_QUESTION", result.ActionCode);
    }

    [Theory]
    [InlineData("Ctrl+Ctrl+KeyN", "DUPLICATE_MODIFIER")]
    [InlineData("Alt++KeyN", "UNSUPPORTED_KEY")]
    [InlineData("Alt+KeyN+KeyP", "UNSUPPORTED_KEY")]
    [InlineData("Alt+N", "UNSUPPORTED_KEY")]
    [InlineData("KeyN", "MODIFIER_REQUIRED")]
    [InlineData("Shift+KeyN", "MODIFIER_REQUIRED")]
    [InlineData("Ctrl", "MODIFIER_REQUIRED")]
    [InlineData("Ctrl+KeyW", "RESERVED_KEY_COMBINATION")]
    [InlineData("Meta+Shift+KeyW", "RESERVED_KEY_COMBINATION")]
    [InlineData("", "INVALID_KEY_COMBINATION")]
    public void UnsafeOrAmbiguousCombinationsAreRejected(string combination, string code)
    {
        var exception = Assert.Throws<UserShortcutException>(() => UserShortcutRules.NormalizeCombination(combination));
        Assert.Equal(UserShortcutError.InvalidRequest, exception.Error);
        Assert.Equal(code, exception.Code);
    }

    [Fact]
    public void KeyboardQuestionNavigationDoesNotChangeTheExistingGestureContract()
    {
        var catalog = new InputActionCatalog();
        var gestures = new GestureCatalog(catalog);
        Assert.Equal(9, gestures.Actions.Count);
        Assert.DoesNotContain(gestures.Actions, action => action.Code == "NEXT_QUESTION");
        Assert.Contains(catalog.KeyboardActions, action => action.Code == "NEXT_QUESTION");
        Assert.Contains(catalog.KeyboardActions, action => action.Code == "PREVIOUS_QUESTION");
        Assert.Contains(gestures.Actions, action => action.Code == "NEXT_ITEM");
        Assert.Throws<UserShortcutException>(() => UserShortcutRules.Normalize(
            new UserShortcutRequest("RUN_ARBITRARY_SCRIPT", "Alt+KeyN", true), catalog));
    }
}
