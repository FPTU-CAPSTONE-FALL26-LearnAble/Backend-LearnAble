using System.ComponentModel.DataAnnotations;

namespace LearnAble.BE.API.Models.RequestModel;

public sealed class AudioUploadRequest
{
    [Required]
    public IFormFile File { get; set; } = null!;
}
