using System.Text.Json.Serialization;

namespace LearnAble.BE.API.Models.RequestModel;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class GestureConfigurationRequestModel
{
    public bool? IsEnabled { get; set; }
    public string PreferredHand { get; set; } = "";
    public decimal? ConfidenceThreshold { get; set; }
    public int? HoldDurationMs { get; set; }
    public int? CooldownMs { get; set; }
    public bool? RequireRelease { get; set; }
    public List<GestureBindingRequestModel>? Bindings { get; set; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class GestureBindingRequestModel
{
    public string GestureCode { get; set; } = "";
    public string ActionCode { get; set; } = "";
    public bool? IsEnabled { get; set; }
}

public sealed class GestureHistoryQueryRequestModel
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}
