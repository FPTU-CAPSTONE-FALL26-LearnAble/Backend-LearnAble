using System.ComponentModel.DataAnnotations;

namespace LearnAble.BE.API.Models.RequestModel;

public sealed class StudentPhotoUploadRequestModel
{
    [Required] public IFormFile File { get; set; } = null!;
    public Guid? ExpectedRevision { get; set; }
}
