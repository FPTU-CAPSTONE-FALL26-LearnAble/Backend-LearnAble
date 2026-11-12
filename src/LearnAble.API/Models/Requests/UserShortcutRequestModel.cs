using System.Text.Json.Serialization;

namespace LearnAble.BE.API.Models.RequestModel;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class UserShortcutRequestModel
{
    public string ActionCode { get; set; } = string.Empty;
    public string KeyCombination { get; set; } = string.Empty;
    public bool? IsEnabled { get; set; }
}
