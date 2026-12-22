using System.ComponentModel.DataAnnotations;

namespace LearnAble.BE.API.Models.RequestModel;

public sealed class FaceMatchRequestModel
{
    [Required] public List<IFormFile> Frames { get; set; } = new();
}
public sealed record FaceConfirmRequestModel([Required, StringLength(64, MinimumLength = 64)] string Ticket);
public sealed record FaceConsentRequestModel(bool Enabled, int PolicyVersion);
