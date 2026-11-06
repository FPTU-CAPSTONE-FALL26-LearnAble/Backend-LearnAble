using System.Text.Json.Serialization;

namespace LearnAble.BE.API.Models.RequestModel;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class ExtendExamTimeRequestModel
{
    public Guid OperationId { get; set; }
    public int AdditionalMinutes { get; set; }
    public string Reason { get; set; } = "";
}
