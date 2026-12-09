namespace LearnAble.BE.Repositories.Queries;

public sealed record ExamRoomRealtimeAccessData(string Role, bool Active, bool MustChangePassword,
    long SecurityVersion, bool Assigned, Guid? SessionId = null);
