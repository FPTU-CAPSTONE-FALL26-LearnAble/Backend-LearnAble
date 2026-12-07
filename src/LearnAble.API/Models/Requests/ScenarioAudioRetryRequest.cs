using System.ComponentModel.DataAnnotations;

namespace LearnAble.BE.API.Models.RequestModel;

public sealed record ScenarioAudioRetryRequest(
    [property: RegularExpression("^(vi|en)$")] string Language = "vi",
    [property: MaxLength(100)] string? VoiceId = null);
