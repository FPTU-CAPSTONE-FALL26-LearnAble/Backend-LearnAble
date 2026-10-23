using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories;
public partial class LearnAbleDbContext
{
    private async Task<List<Guid>?> SchedulingUniversitiesOfAsync(object entity, CancellationToken ct)
    {
        switch (entity)
        {
            case ExamRoom room:
                return new List<Guid>
                {
                    room.UniversityId
                };
            case RoomSeat seat:
                return new List<Guid>
                {
                    await UniversityOfAsync<ExamRoom>(seat.ExamRoomId, x => x.UniversityId, ct)
                };
            case ExamShift shift:
                return new List<Guid>
                {
                    await UniversityOfAsync<ExamRoom>(shift.ExamRoomId, x => x.UniversityId, ct)
                };
            case ExamSchedule schedule:
                var universities = new List<Guid>
                {
                    await UniversityOfAsync<ExamSubject>(schedule.ExamSubjectId, x => x.Subject.UniversityId, ct),
                    await UniversityOfAsync<ExamShift>(schedule.ExamShiftId, x => x.ExamRoom.UniversityId, ct)
                };
                if (schedule.OpenedBy.HasValue)
                {
                    universities.Add(await UniversityOfAsync<AppUser>(schedule.OpenedBy.Value, x => x.UniversityId, ct));
                }

                return universities;
            case ExamEnrollment enrollment:
                return new List<Guid>
                {
                    await UniversityOfAsync<ExamSchedule>(enrollment.ExamScheduleId, x => x.ExamSubject.Subject.UniversityId, ct),
                    await UniversityOfAsync<StudentProfile>(enrollment.StudentId, x => x.AppUser.UniversityId, ct)
                };
            case InvigilatorAssignment assignment:
                return new List<Guid>
                {
                    await UniversityOfAsync<ExamSchedule>(assignment.ExamScheduleId, x => x.ExamSubject.Subject.UniversityId, ct),
                    await UniversityOfAsync<LecturerProfile>(assignment.LecturerId, x => x.AppUser.UniversityId, ct)
                };
            case StudentExamSheet sheet:
                var roomId = await ExamEnrollments.IgnoreQueryFilters().Where(x => x.EnrollmentId == sheet.EnrollmentId).Select(x => x.ExamSchedule.ExamShift.ExamRoomId).SingleOrDefaultAsync(ct);
                if (!await RoomSeats.IgnoreQueryFilters().AnyAsync(x => x.SeatId == sheet.SeatId && x.ExamRoomId == roomId, ct))
                {
                    throw new UniversityAccessException("Seat must belong to the scheduled room.");
                }

                var sheetUniversities = new List<Guid>
                {
                    await UniversityOfAsync<ExamEnrollment>(sheet.EnrollmentId, x => x.ExamSchedule.ExamSubject.Subject.UniversityId, ct),
                    await UniversityOfAsync<RoomSeat>(sheet.SeatId, x => x.ExamRoom.UniversityId, ct)
                };
                if (sheet.CheckedInBy.HasValue)
                {
                    sheetUniversities.Add(await UniversityOfAsync<AppUser>(sheet.CheckedInBy.Value, x => x.UniversityId, ct));
                }

                if (sheet.CheckedOutBy.HasValue)
                {
                    sheetUniversities.Add(await UniversityOfAsync<AppUser>(sheet.CheckedOutBy.Value, x => x.UniversityId, ct));
                }

                return sheetUniversities;
            default:
                return null;
        }
    }
}
