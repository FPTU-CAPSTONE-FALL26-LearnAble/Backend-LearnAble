namespace LearnAble.BE.Services.DTOs;
public sealed record SharedExamShiftRequest(
    Guid ExamSubjectId,
    string Name,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    DateTimeOffset EntryOpensAt,
    DateTimeOffset EntryClosesAt,
    IReadOnlyList<Guid> RoomIds
);
public sealed record SharedExamShiftDto(
    Guid ShiftId,
    string Name,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    DateTimeOffset? PublishedAt,
    DateTimeOffset? OpenedAt,
    string Status,
    uint Revision,
    IReadOnlyList<Guid> ScheduleIds,
    Guid ExamSubjectId,
    bool HasImage
);
public sealed record SharedShiftRoomPreviewDto(
    Guid RoomId,
    string Name,
    int AvailableComputerSeats,
    int AvailableCameraSeats
);
public sealed record ShiftPaperSelectionDto(
    Guid SelectionId,
    Guid ShiftId,
    Guid VersionId,
    Guid OperationId,
    DateTimeOffset SelectedAt,
    DateTimeOffset? ReleasedAt,
    DateTimeOffset? ConsumedAt
);
