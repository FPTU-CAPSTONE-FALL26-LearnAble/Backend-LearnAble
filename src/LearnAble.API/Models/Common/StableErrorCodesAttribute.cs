namespace LearnAble.BE.API.Models.Common;

/// <summary>Marks endpoints whose 400 validation responses carry the stable code VALIDATION_FAILED as errors[0].</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class StableErrorCodesAttribute : Attribute
{
    public const string ValidationFailed = "VALIDATION_FAILED";
}
