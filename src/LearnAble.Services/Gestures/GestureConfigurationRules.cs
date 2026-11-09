using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Gestures;

public static class GestureConfigurationRules
{
    public static GestureConfigurationRequest Normalize(GestureConfigurationRequest request, IGestureCatalog catalog)
    {
        void Check(bool valid, string code, string message)
        {
            if (!valid) throw new GestureConfigurationException(GestureConfigurationError.InvalidRequest, code, message);
        }
        var hand = new[] { "Left", "Right", "Either" }.FirstOrDefault(value => value.Equals(request.PreferredHand?.Trim(), StringComparison.OrdinalIgnoreCase));
        Check(hand is not null, "INVALID_HAND", "Preferred hand must be Left, Right or Either.");
        Check(request.ConfidenceThreshold is >= 0 and <= 1 && decimal.Round(request.ConfidenceThreshold, 4) == request.ConfidenceThreshold,
            "INVALID_CONFIDENCE", "Confidence must be 0..1 with at most four decimal places.");
        Check(request.HoldDurationMs is >= 0 and <= 10000 && request.CooldownMs is >= 0 and <= 60000,
            "INVALID_TIMING", "Hold must be 0..10000 ms and cooldown 0..60000 ms.");
        Check(request.Bindings is { Count: <= 256 } && request.Bindings.All(binding => binding is not null),
            "INVALID_BINDINGS", "Supply at most 256 non-null bindings.");
        var bindings = new List<GestureBindingRequest>();
        foreach (var binding in request.Bindings!)
        {
            var gesture = binding.GestureCode?.Trim().ToUpperInvariant() ?? "";
            var action = binding.ActionCode?.Trim().ToUpperInvariant() ?? "";
            Check(gesture.Length is > 0 and <= 64 && action.Length is > 0 and <= 64,
                "INVALID_CODE", "Codes must contain 1..64 characters.");
            Check(catalog.Gestures.Any(item => item.Code == gesture), "UNSUPPORTED_GESTURE", "The gesture is not supported by the shared catalog.");
            Check(catalog.Actions.Any(item => item.Code == action), "UNSUPPORTED_ACTION", "The action is not supported by the shared catalog.");
            bindings.Add(new(gesture, action, binding.IsEnabled));
        }
        Check(bindings.Select(binding => binding.GestureCode).Distinct(StringComparer.Ordinal).Count() == bindings.Count,
            "DUPLICATE_GESTURE", "Each gesture can appear only once in a version, including disabled bindings.");
        Check(!request.IsEnabled || bindings.Any(binding => binding.IsEnabled), "NO_ENABLED_BINDINGS", "Enable at least one supported binding before enabling gestures.");
        return request with { PreferredHand = hand!, Bindings = bindings.OrderBy(binding => binding.GestureCode, StringComparer.Ordinal).ToList() };
    }

    public static bool SameContent(GestureConfigurationDto current, GestureConfigurationRequest request)
    {
        return current.IsEnabled == request.IsEnabled && current.PreferredHand == request.PreferredHand &&
            current.ConfidenceThreshold == request.ConfidenceThreshold && current.HoldDurationMs == request.HoldDurationMs &&
            current.CooldownMs == request.CooldownMs && current.RequireRelease == request.RequireRelease &&
            current.Bindings.Select(binding => new GestureBindingRequest(binding.GestureCode, binding.ActionCode, binding.IsEnabled))
                .SequenceEqual(request.Bindings);
    }
}
