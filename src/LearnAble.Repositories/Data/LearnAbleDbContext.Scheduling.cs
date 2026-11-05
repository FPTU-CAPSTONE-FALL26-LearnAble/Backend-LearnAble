using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories;
public partial class LearnAbleDbContext
{
    // Attempt children are often added with their attempt in one SaveChanges; resolve the parent from the tracker first.
    private async Task<Guid> AttemptUniversityAsync(Guid attemptId, CancellationToken ct)
    {
        var tracked = ChangeTracker.Entries<ExamAttempt>().FirstOrDefault(x => x.Entity.AttemptId == attemptId)?.Entity;
        return tracked is null
            ? await UniversityOfAsync<ExamAttempt>(attemptId, x => x.Enrollment.ExamSchedule.ExamSubject.Subject.UniversityId, ct)
            : await UniversityOfAsync<ExamEnrollment>(tracked.EnrollmentId, x => x.ExamSchedule.ExamSubject.Subject.UniversityId, ct);
    }

    private async Task<List<Guid>?> SchedulingUniversitiesOfAsync(object entity, CancellationToken ct)
    {
        switch (entity)
        {
            case ExamResult result:
                var resultUniversities = new List<Guid> { await AttemptUniversityAsync(result.AttemptId, ct), await UniversityOfAsync<AppUser>(result.GradedBy, x => x.UniversityId, ct) };
                if (result.ReviewedBy.HasValue)
                {
                    resultUniversities.Add(await UniversityOfAsync<AppUser>(result.ReviewedBy.Value, x => x.UniversityId, ct));
                }
                return resultUniversities;
            case ExamQuestionResult grade:
                var gradeUniversities = new List<Guid> { await AttemptUniversityAsync(grade.AttemptId, ct) };
                if (grade.GradedBy.HasValue)
                {
                    gradeUniversities.Add(await UniversityOfAsync<AppUser>(grade.GradedBy.Value, x => x.UniversityId, ct));
                }
                return gradeUniversities;
            case ExamGradingAssignment gradingAssignment:
                if (!await AppUsers.IgnoreQueryFilters().AnyAsync(u => u.UserId == gradingAssignment.LecturerId && u.Role == LearnAble.BE.Repositories.Enums.UserRole.Lecturer, ct))
                {
                    throw new UniversityAccessException("A grading assignment requires a Lecturer account.");
                }
                return new List<Guid> { await AttemptUniversityAsync(gradingAssignment.AttemptId, ct),
                    await UniversityOfAsync<LecturerProfile>(gradingAssignment.LecturerId, x => x.AppUser.UniversityId, ct),
                    await UniversityOfAsync<AppUser>(gradingAssignment.AssignedBy, x => x.UniversityId, ct) };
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
                if (schedule.ResultsReleasedBy.HasValue)
                {
                    universities.Add(await UniversityOfAsync<AppUser>(schedule.ResultsReleasedBy.Value, x => x.UniversityId, ct));
                }
                if (schedule.OpenedBy.HasValue)
                {
                    universities.Add(await UniversityOfAsync<AppUser>(schedule.OpenedBy.Value, x => x.UniversityId, ct));
                }

                if (schedule.ExamPaperId.HasValue)
                {
                    if (!await ExamPapers.IgnoreQueryFilters().AnyAsync(x => x.ExamPaperId == schedule.ExamPaperId.Value && x.ExamSubjectId == schedule.ExamSubjectId, ct))
                    {
                        throw new UniversityAccessException("Selected paper must belong to the scheduled exam subject.");
                    }

                    universities.Add(await UniversityOfAsync<ExamPaper>(schedule.ExamPaperId.Value, x => x.ExamSubject.Subject.UniversityId, ct));
                }

                return universities;
            case ExamAttempt attempt:
                var scheduledSubject = await ExamEnrollments.IgnoreQueryFilters().Where(x => x.EnrollmentId == attempt.EnrollmentId).Select(x => (Guid?)x.ExamSchedule.ExamSubjectId).SingleOrDefaultAsync(ct);
                if (!await ExamPapers.IgnoreQueryFilters().AnyAsync(x => x.ExamPaperId == attempt.ExamPaperId && x.ExamSubjectId == scheduledSubject, ct))
                {
                    throw new UniversityAccessException("Attempt paper must belong to the scheduled exam subject.");
                }

                return new List<Guid>
                {
                    await UniversityOfAsync<ExamEnrollment>(attempt.EnrollmentId, x => x.ExamSchedule.ExamSubject.Subject.UniversityId, ct),
                    await UniversityOfAsync<ExamPaper>(attempt.ExamPaperId, x => x.ExamSubject.Subject.UniversityId, ct)
                };
            case AttemptQuestionSnapshot snapshot:
                return new List<Guid>
                {
                    await AttemptUniversityAsync(snapshot.AttemptId, ct),
                    await UniversityOfAsync<ExamQuestion>(snapshot.ExamQuestionId, x => x.ExamPaper.ExamSubject.Subject.UniversityId, ct)
                };
            case AttemptAnswer answer:
                return new List<Guid>
                {
                    await AttemptUniversityAsync(answer.AttemptId, ct)
                };
            case ExamOperation operation:
                return new List<Guid>
                {
                    await AttemptUniversityAsync(operation.AttemptId, ct)
                };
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
