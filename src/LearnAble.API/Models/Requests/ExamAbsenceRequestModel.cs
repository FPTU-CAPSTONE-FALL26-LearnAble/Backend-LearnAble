namespace LearnAble.BE.API.Models.RequestModel;
public sealed class ExamAbsenceRequestModel
{
    public Guid OperationId { get; set; }
    public string? Note { get; set; }
}
