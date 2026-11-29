namespace LearnAble.BE.API.Models.RequestModel;
public sealed record SharedExamShiftRequestModel(
    Guid ExamSubjectId,
    string Name,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    DateTimeOffset EntryOpensAt,
    DateTimeOffset EntryClosesAt,
    List<Guid> RoomIds
);
public sealed record ShiftPaperSelectionRequestModel(Guid OperationId);

public sealed class UploadExamShiftImageRequestModel
{
    public IFormFile File { get; set; } = null!;
}
