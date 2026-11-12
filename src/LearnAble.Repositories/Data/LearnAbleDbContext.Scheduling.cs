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
                if (result.MarkingCompletedBy.HasValue)
                {
                    resultUniversities.Add(await UniversityOfAsync<LecturerProfile>(result.MarkingCompletedBy.Value, x => x.AppUser.UniversityId, ct));
                }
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
                var shiftUniversities = new List<Guid> { await UniversityOfAsync<ExamRoom>(shift.ExamRoomId, x => x.UniversityId, ct) };
                if (shift.SharedExamSubjectId.HasValue) shiftUniversities.Add(await UniversityOfAsync<ExamSubject>(shift.SharedExamSubjectId.Value, e => e.Subject.UniversityId, ct));
                return shiftUniversities;
            case ExamSchedule schedule:
                await ValidateScheduleAvailabilityLinkAsync(schedule, ct);
                var universities = new List<Guid>
                {
                    await UniversityOfAsync<ExamSubject>(schedule.ExamSubjectId, x => x.Subject.UniversityId, ct),
                    await ShiftUniversityAsync(schedule.ExamShiftId, ct)
                };
                if (schedule.RoomId.HasValue) universities.Add(await UniversityOfAsync<ExamRoom>(schedule.RoomId.Value, r => r.UniversityId, ct));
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
                if (attempt.PaperVersionId.HasValue && !await Set<ExamPaperVersion>().IgnoreQueryFilters().AnyAsync(v => v.PaperVersionId == attempt.PaperVersionId && v.ExamPaperId == attempt.ExamPaperId, ct))
                    throw new UniversityAccessException("Attempt must use the selected paper's immutable version.");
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
                    await ScheduleUniversityAsync(enrollment.ExamScheduleId, ct),
                    await UniversityOfAsync<StudentProfile>(enrollment.StudentId, x => x.AppUser.UniversityId, ct)
                };
            case InvigilatorAssignment assignment:
                await ValidateInvigilatorAvailabilityLinkAsync(assignment, ct);
                return new List<Guid>
                {
                    await ScheduleUniversityAsync(assignment.ExamScheduleId, ct),
                    await UniversityOfAsync<LecturerProfile>(assignment.LecturerId, x => x.AppUser.UniversityId, ct)
                };
            case StudentExamSheet sheet:
                var roomId = await EnrollmentRoomAsync(sheet.EnrollmentId, ct);
                if (!await RoomSeats.IgnoreQueryFilters().AnyAsync(x => x.SeatId == sheet.SeatId && x.ExamRoomId == roomId, ct))
                {
                    throw new UniversityAccessException("Seat must belong to the scheduled room.");
                }

                var sheetUniversities = new List<Guid>
                {
                    await EnrollmentUniversityAsync(sheet.EnrollmentId, ct),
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
