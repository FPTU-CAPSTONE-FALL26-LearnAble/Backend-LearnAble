using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.Services.Implementations;

public sealed partial class ExamScheduleBulkService
{
    private static BulkExamScheduleRequest Normalize(BulkExamScheduleRequest request)
    {
        if (request.RequestId == Guid.Empty || request.ExamSubjectId == Guid.Empty || string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 250 ||
            request.RoomIds is null || request.RoomIds.Count is < 1 or > 100 || request.RoomIds.Contains(Guid.Empty) || request.RoomIds.Distinct().Count() != request.RoomIds.Count ||
            request.Students is null || request.Students.Count is < 1 or > 10000 || request.Students.Any(student => student is null || student.StudentId == Guid.Empty || student.ExtraTimeMinutes is < 0 or > 1440 || student.AccommodationNotes?.Length > 2000) ||
            request.Students.Select(student => student.StudentId).Distinct().Count() != request.Students.Count ||
            request.LecturerIds is null || request.LecturerIds.Count is < 1 or > 500 || request.LecturerIds.Contains(Guid.Empty) || request.LecturerIds.Distinct().Count() != request.LecturerIds.Count ||
            request.InvigilatorsPerRoom is < 1 or > 10 || request.InvigilationSlotId == Guid.Empty)
        {
            throw new InvalidRequestException("Invalid batch: supply unique nonempty IDs, 1..100 rooms, 1..10000 students, 1..500 lecturers and 1..10 invigilators per room.");
        }
        if (!LearnAble.BE.Services.Exams.ExamScheduleTimeRules.EntryWindowFits(request.StartsAt, request.EndsAt, request.EntryOpensAt, request.EntryClosesAt))
        {
            throw new InvalidRequestException("The entry window must open before it closes and be within the shift.");
        }
        return request with
        {
            Name = request.Name.Trim(), StartsAt = request.StartsAt.ToUniversalTime(), EndsAt = request.EndsAt.ToUniversalTime(),
            EntryOpensAt = request.EntryOpensAt.ToUniversalTime(), EntryClosesAt = request.EntryClosesAt.ToUniversalTime(),
            RoomIds = request.RoomIds.Order().ToList(), LecturerIds = request.LecturerIds.Order().ToList(),
            Students = request.Students.OrderBy(student => student.StudentId).ToList()
        };
    }
}
