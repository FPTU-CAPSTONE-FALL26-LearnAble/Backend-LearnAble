namespace LearnAble.BE.API.Models.ResponseModel;
public sealed record SharedExamShiftResponseModel(
    Guid ShiftId,
    string Name,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    DateTimeOffset? PublishedAt,
    DateTimeOffset? OpenedAt,
    string Status,
    string ETag,
    IReadOnlyList<Guid> ScheduleIds,
    Guid ExamSubjectId,
    string? ImageUrl
);
public sealed record SharedShiftRoomPreviewResponseModel(
    Guid RoomId,
    string Name,
    int AvailableComputerSeats,
    int AvailableCameraSeats
);
public sealed record ShiftPaperSelectionResponseModel(
    Guid SelectionId,
    Guid ShiftId,
    Guid VersionId,
    Guid OperationId,
    DateTimeOffset SelectedAt,
    DateTimeOffset? ReleasedAt,
    DateTimeOffset? ConsumedAt
);
