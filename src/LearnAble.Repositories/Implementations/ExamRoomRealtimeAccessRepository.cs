using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using Microsoft.EntityFrameworkCore;
namespace LearnAble.BE.Repositories.Implementations;

public sealed class ExamRoomRealtimeAccessRepository(DbContextOptions<LearnAbleDbContext> options) : IExamRoomRealtimeAccessRepository
{
    public async Task<ExamRoomRealtimeAccessData?> GetAsync(Guid scheduleId, Guid universityId, Guid userId, CancellationToken token)
    {
        // Background delivery has no HTTP tenant context. Bound every query explicitly to the authenticated university.
        await using var database = new LearnAbleDbContext(options);
        var user = await database.AppUsers.AsNoTracking().SingleOrDefaultAsync(user => user.UserId == userId && user.UniversityId == universityId, token);
        if (user is null || !await database.ExamSchedules.AnyAsync(schedule => schedule.ExamScheduleId == scheduleId &&
            schedule.ExamSubject.Subject.UniversityId == universityId, token))
        {
            return null;
        }
        var assigned = await database.InvigilatorAssignments.AnyAsync(assignment => assignment.ExamScheduleId == scheduleId &&
            assignment.LecturerId == userId && assignment.Status == InvigilatorAssignmentStatus.Assigned, token);
        return new(user.Role.ToString(), user.Status == UserStatus.Active, user.MustChangePassword, user.SecurityVersion, assigned, user.ActiveSessionId);
    }
}
