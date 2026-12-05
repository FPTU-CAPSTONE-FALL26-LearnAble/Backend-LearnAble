namespace LearnAble.BE.API.Models.RequestModel;

public sealed class QuestionImportRequestModel : QuestionImportValidationRequestModel
{
    public uint? ExpectedPaperRevision { get; set; }
    public string ExpectedFileSha256 { get; set; } = string.Empty;
    public string? ExpectedWarningFingerprint { get; set; }
    public bool AcknowledgeWarnings { get; set; }
}
