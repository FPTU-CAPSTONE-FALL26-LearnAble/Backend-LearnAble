namespace LearnAble.BE.Services.Interfaces;

public enum ExamRoomChangeKind { AttendanceChanged, RoomOpened, RoomClosed, AttendanceFinalized }

public interface IExamRoomChangePublisher
{
    // Enqueue an invalidation only after the database transaction has committed.
    void Publish(Guid scheduleId, ExamRoomChangeKind changeKind);
}
