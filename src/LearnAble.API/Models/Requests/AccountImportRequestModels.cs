using System.ComponentModel.DataAnnotations;
namespace LearnAble.BE.API.Models.RequestModel;

public sealed class AccountImportUploadRequestModel
{
    [Required] public string Role { get; set; } = "";
    public Guid? UniversityId { get; set; }
    /// <summary>Optional JPEG/PNG photos named by UserCode for any supported role. Cannot be combined with embedded Excel photos.</summary>
    public IFormFile? PhotosZip { get; set; }
    [Required] public IFormFile File { get; set; } = null!;
}
public sealed record AccountImportCommitRequestModel(Guid OperationId, Guid ExpectedRevision);
