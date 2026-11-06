using System.Text.Json.Serialization;

namespace LearnAble.BE.API.Models.RequestModel;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class MarkingCompletionRequestModel
{
    public bool? Completed { get; set; }
    public string? Note { get; set; }
}
