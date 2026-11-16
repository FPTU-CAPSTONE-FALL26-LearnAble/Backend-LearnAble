using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories;
public partial class LearnAbleDbContext
{
    // Attempt children are often added with their attempt in one SaveChanges; resolve the parent from the tracker first.
    private async Task<Guid> AttemptUniversityAsync(Guid attemptId, CancellationToken cancellationToken)
    {
        var tracked = ChangeTracker.Entries<ExamAttempt>().FirstOrDefault(x => x.Entity.AttemptId == attemptId)?.Entity;
        return tracked is null ? await UniversityOfAsync<ExamAttempt>(attemptId, x => x.Enrollment.ExamSchedule.ExamSubject.Subject.UniversityId, cancellationToken) : await UniversityOfAsync<ExamEnrollment>(tracked.EnrollmentId, x => x.ExamSchedule.ExamSubject.Subject.UniversityId, cancellationToken);
    }

    private async Task<List<Guid>?> SchedulingUniversitiesOfAsync(object entity, CancellationToken cancellationToken)
    {
        switch (entity)
        {
            case ExamAttemptIntegrityReview integrityReview:
                return new List<Guid> { integrityReview.UniversityId, await AttemptUniversityAsync(integrityReview.AttemptId, cancellationToken) };
            case ExamAttemptMonitoringState monitoring:
                return new List<Guid> { await AttemptUniversityAsync(monitoring.AttemptId, cancellationToken) };
            case ExamAttemptSignalIncident incident:
                return new List<Guid> { await AttemptUniversityAsync(incident.AttemptId, cancellationToken) };
            case ExamAttemptIntegrityEvent integrityEvent:
                var eventUniversities = new List<Guid> { await AttemptUniversityAsync(integrityEvent.AttemptId, cancellationToken) };
                if (integrityEvent.ActorId.HasValue)
                {
                    eventUniversities.Add(await UniversityOfAsync<AppUser>(integrityEvent.ActorId.Value, actor => actor.UniversityId, cancellationToken));
                }
                return eventUniversities;
            case ExamActivitySession activitySession:
                return new List<Guid>
                {
                    activitySession.UniversityId,
                    await AttemptUniversityAsync(activitySession.AttemptId, cancellationToken)
                };
            case ExamActivityLog activity:
                var sessionUniversity = await UniversityOfAsync<ExamActivitySession>(activity.SessionId, session => session.UniversityId, cancellationToken);
                return new List<Guid> { sessionUniversity, await AttemptUniversityAsync(activity.AttemptId, cancellationToken) };
            case ProctoringRecording recording:
                return new List<Guid>
                {
                    recording.UniversityId,
                    await AttemptUniversityAsync(recording.AttemptId, cancellationToken)
                };
            case ProctoringRecordingSegment segment:
                var trackedRecording = ChangeTracker.Entries<ProctoringRecording>()
                    .FirstOrDefault(entry => entry.Entity.RecordingId == segment.RecordingId)?.Entity;
                var recordingUniversity = trackedRecording is null
                    ? await UniversityOfAsync<ProctoringRecording>(segment.RecordingId, item => item.UniversityId, cancellationToken)
                    : trackedRecording.UniversityId;
                return new List<Guid> { recordingUniversity };
            case ExamResult result:
                var resultUniversities = new List<Guid>
                {
                    await AttemptUniversityAsync(result.AttemptId, cancellationToken),
                    await UniversityOfAsync<AppUser>(result.GradedBy, x => x.UniversityId, cancellationToken)
                };
                if (result.MarkingCompletedBy.HasValue)
                {
                    resultUniversities.Add(await UniversityOfAsync<LecturerProfile>(result.MarkingCompletedBy.Value, x => x.AppUser.UniversityId, cancellationToken));
                }

                if (result.ReviewedBy.HasValue)
                {
                    resultUniversities.Add(await UniversityOfAsync<AppUser>(result.ReviewedBy.Value, x => x.UniversityId, cancellationToken));
                }

                return resultUniversities;
            case ExamQuestionResult grade:
                var gradeUniversities = new List<Guid>
                {
                    await AttemptUniversityAsync(grade.AttemptId, cancellationToken)
                };
                if (grade.GradedBy.HasValue)
                {
                    gradeUniversities.Add(await UniversityOfAsync<AppUser>(grade.GradedBy.Value, x => x.UniversityId, cancellationToken));
                }

                return gradeUniversities;
            case ExamGradingAssignment gradingAssignment:
                if (!await AppUsers.IgnoreQueryFilters().AnyAsync(u => u.UserId == gradingAssignment.LecturerId && u.Role == LearnAble.BE.Repositories.Enums.UserRole.Lecturer, cancellationToken))
                {
                    throw new UniversityAccessException("A grading assignment requires a Lecturer account.");
                }

                return new List<Guid>
                {
                    await AttemptUniversityAsync(gradingAssignment.AttemptId, cancellationToken),
                    await UniversityOfAsync<LecturerProfile>(gradingAssignment.LecturerId, x => x.AppUser.UniversityId, cancellationToken),
                    await UniversityOfAsync<AppUser>(gradingAssignment.AssignedBy, x => x.UniversityId, cancellationToken)
                };
            case ExamRoom room:
                return new List<Guid>
                {
                    room.UniversityId
                };
            case RoomSeat seat:
                return new List<Guid>
                {
                    await UniversityOfAsync<ExamRoom>(seat.ExamRoomId, x => x.UniversityId, cancellationToken)
                };
            case ExamShift shift:
                var shiftUniversities = new List<Guid>
                {
                    await UniversityOfAsync<ExamRoom>(shift.ExamRoomId, x => x.UniversityId, cancellationToken)
                };
                if (shift.SharedExamSubjectId.HasValue)
                {
                    shiftUniversities.Add(await UniversityOfAsync<ExamSubject>(shift.SharedExamSubjectId.Value, e => e.Subject.UniversityId, cancellationToken));
                }

                return shiftUniversities;
            case ExamSchedule schedule:
                await ValidateScheduleAvailabilityLinkAsync(schedule, cancellationToken);
                var universities = new List<Guid>
                {
                    await UniversityOfAsync<ExamSubject>(schedule.ExamSubjectId, x => x.Subject.UniversityId, cancellationToken),
                    await ShiftUniversityAsync(schedule.ExamShiftId, cancellationToken)
                };
                if (schedule.RoomId.HasValue)
                {
                    universities.Add(await UniversityOfAsync<ExamRoom>(schedule.RoomId.Value, r => r.UniversityId, cancellationToken));
                }

                if (schedule.ResultsReleasedBy.HasValue)
                {
                    universities.Add(await UniversityOfAsync<AppUser>(schedule.ResultsReleasedBy.Value, x => x.UniversityId, cancellationToken));
                }

                if (schedule.OpenedBy.HasValue)
                {
                    universities.Add(await UniversityOfAsync<AppUser>(schedule.OpenedBy.Value, x => x.UniversityId, cancellationToken));
                }

                if (schedule.ExamPaperId.HasValue)
                {
                    if (!await ExamPapers.IgnoreQueryFilters().AnyAsync(x => x.ExamPaperId == schedule.ExamPaperId.Value && x.ExamSubjectId == schedule.ExamSubjectId, cancellationToken))
                    {
                        throw new UniversityAccessException("Selected paper must belong to the scheduled exam subject.");
                    }

                    universities.Add(await UniversityOfAsync<ExamPaper>(schedule.ExamPaperId.Value, x => x.ExamSubject.Subject.UniversityId, cancellationToken));
                }

                return universities;
            case ExamAttempt attempt:
                if (attempt.PaperVersionId.HasValue && !await Set<ExamPaperVersion>().IgnoreQueryFilters().AnyAsync(v => v.PaperVersionId == attempt.PaperVersionId && v.ExamPaperId == attempt.ExamPaperId, cancellationToken))
                {
                    throw new UniversityAccessException("Attempt must use the selected paper's immutable version.");
                }

                var scheduledSubject = await ExamEnrollments.IgnoreQueryFilters().Where(x => x.EnrollmentId == attempt.EnrollmentId).Select(x => (Guid? )x.ExamSchedule.ExamSubjectId).SingleOrDefaultAsync(cancellationToken);
                if (!await ExamPapers.IgnoreQueryFilters().AnyAsync(x => x.ExamPaperId == attempt.ExamPaperId && x.ExamSubjectId == scheduledSubject, cancellationToken))
                {
                    throw new UniversityAccessException("Attempt paper must belong to the scheduled exam subject.");
                }

                return new List<Guid>
                {
                    await UniversityOfAsync<ExamEnrollment>(attempt.EnrollmentId, x => x.ExamSchedule.ExamSubject.Subject.UniversityId, cancellationToken),
                    await UniversityOfAsync<ExamPaper>(attempt.ExamPaperId, x => x.ExamSubject.Subject.UniversityId, cancellationToken)
                };
            case AttemptQuestionSnapshot snapshot:
                return new List<Guid>
                {
                    await AttemptUniversityAsync(snapshot.AttemptId, cancellationToken),
                    await UniversityOfAsync<ExamQuestion>(snapshot.ExamQuestionId, x => x.ExamPaper.ExamSubject.Subject.UniversityId, cancellationToken)
                };
            case AttemptAnswer answer:
                return new List<Guid>
                {
                    await AttemptUniversityAsync(answer.AttemptId, cancellationToken)
                };
            case ExamOperation operation:
                return new List<Guid>
                {
                    await AttemptUniversityAsync(operation.AttemptId, cancellationToken)
                };
            case ExamEnrollment enrollment:
                return new List<Guid>
                {
                    await ScheduleUniversityAsync(enrollment.ExamScheduleId, cancellationToken),
                    await UniversityOfAsync<StudentProfile>(enrollment.StudentId, x => x.AppUser.UniversityId, cancellationToken)
                };
            case InvigilatorAssignment assignment:
                await ValidateInvigilatorAvailabilityLinkAsync(assignment, cancellationToken);
                return new List<Guid>
                {
                    await ScheduleUniversityAsync(assignment.ExamScheduleId, cancellationToken),
                    await UniversityOfAsync<LecturerProfile>(assignment.LecturerId, x => x.AppUser.UniversityId, cancellationToken)
                };
            case StudentExamSheet sheet:
                var roomId = await EnrollmentRoomAsync(sheet.EnrollmentId, cancellationToken);
                if (!await RoomSeats.IgnoreQueryFilters().AnyAsync(x => x.SeatId == sheet.SeatId && x.ExamRoomId == roomId, cancellationToken))
                {
                    throw new UniversityAccessException("Seat must belong to the scheduled room.");
                }

                var sheetUniversities = new List<Guid>
                {
                    await EnrollmentUniversityAsync(sheet.EnrollmentId, cancellationToken),
                    await UniversityOfAsync<RoomSeat>(sheet.SeatId, x => x.ExamRoom.UniversityId, cancellationToken)
                };
                if (sheet.CheckedInBy.HasValue)
                {
                    sheetUniversities.Add(await UniversityOfAsync<AppUser>(sheet.CheckedInBy.Value, x => x.UniversityId, cancellationToken));
                }

                if (sheet.CheckedOutBy.HasValue)
                {
                    sheetUniversities.Add(await UniversityOfAsync<AppUser>(sheet.CheckedOutBy.Value, x => x.UniversityId, cancellationToken));
                }

                if (sheet.AbsentBy.HasValue)
                {
                    sheetUniversities.Add(await UniversityOfAsync<AppUser>(sheet.AbsentBy.Value, user => user.UniversityId, cancellationToken));
                }

                return sheetUniversities;
            default:
                return null;
        }
    }
}
