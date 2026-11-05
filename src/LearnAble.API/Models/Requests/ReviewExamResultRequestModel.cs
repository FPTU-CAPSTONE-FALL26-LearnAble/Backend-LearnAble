using System.Text.Json.Serialization;

namespace LearnAble.BE.API.Models.RequestModel;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class ReviewExamResultRequestModel
{
    public bool? Reviewed { get; set; }
    public string? Note { get; set; }
}
