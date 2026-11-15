using System.Text.Json.Serialization;

namespace LearnAble.BE.API.Models.RequestModel;

public sealed class UploadQuestionImageRequestModel
{
    public IFormFile File { get; set; } = null!;
    public string Description { get; set; } = "";
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class DescribeQuestionImageRequestModel
{
    public string Description { get; set; } = "";
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class OrderQuestionImagesRequestModel
{
    public List<Guid> ImageIds { get; set; } = new();
}
