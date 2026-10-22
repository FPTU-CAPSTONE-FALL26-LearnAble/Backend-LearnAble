using System.ComponentModel.DataAnnotations;
namespace LearnAble.BE.API.Models.RequestModel;
public sealed class MaterialFileUploadRequest
{
    [Required] public IFormFile File { get; set; } = null!;
}
