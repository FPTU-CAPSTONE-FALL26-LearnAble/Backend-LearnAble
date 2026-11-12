using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;
public partial class ExamRoomOperationRepository
{
    public Task<ExamAttendanceEvent?> GetAttendanceEventAsync(Guid enrollmentId, Guid operationId, CancellationToken cancellationToken)
    {
        return Context.Set<ExamAttendanceEvent>().AsNoTracking().SingleOrDefaultAsync(attendanceEvent => attendanceEvent.EnrollmentId == enrollmentId && attendanceEvent.OperationId == operationId, cancellationToken);
    }

    public Task<bool> HasAttemptAsync(Guid enrollmentId, CancellationToken cancellationToken)
    {
        return Context.ExamAttempts.AnyAsync(attempt => attempt.EnrollmentId == enrollmentId, cancellationToken);
    }

    public void AddAttendanceEvent(ExamAttendanceEvent attendanceEvent)
    {
        Context.Set<ExamAttendanceEvent>().Add(attendanceEvent);
    }

    public void TouchAttendance(StudentExamSheet sheet)
    {
        if (!Context.Database.IsRelational())
        {
            sheet.AttendanceRevision++;
        }
    }
}
