using System.Security.Cryptography;
using System.Text;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Exams;

public sealed class ExamScheduleAllocationPlanner
{
    private sealed record AvailableRoom(BulkScheduleRoomInputDto Room, List<BulkScheduleSeatDto> Seats);

    public BulkExamSchedulePlanDto Build(BulkExamScheduleRequest request, BulkAllocationInputDto input, bool useAllRooms = false)
    {
        var issues = input.Conflicts.ToList();
        void Issue(string code, string type, Guid? id, string message) => issues.Add(new(code, type, id, null, message));
        if (input.IsArchived)
        {
            Issue("EXAM_ARCHIVED", "ExamSubject", request.ExamSubjectId, "The exam is archived.");
        }
        if (!ExamScheduleTimeRules.WithinSemester(request.StartsAt, request.EndsAt, input.SemesterStart, input.SemesterEnd))
        {
            Issue("OUTSIDE_SEMESTER", "ExamSubject", request.ExamSubjectId, "The shift must be within the exam semester.");
        }
        foreach (var room in input.Rooms.Where(room => !room.IsActive))
        {
            Issue("ROOM_INACTIVE", "Room", room.RoomId, "A selected room is inactive.");
        }
        foreach (var student in input.Students)
        {
            if (!student.IsEligible)
            {
                Issue("STUDENT_INACTIVE", "Student", student.UserId, "A selected student is inactive, not studying or has an invalid role.");
            }
        }
        foreach (var lecturer in input.Lecturers.Where(lecturer => !lecturer.IsEligible))
        {
            Issue("LECTURER_INACTIVE", "Lecturer", lecturer.UserId, "A selected lecturer is inactive or has an invalid role.");
        }
        foreach (var student in request.Students)
        {
            if (!ExamScheduleTimeRules.DurationFits(request.EndsAt, request.EntryClosesAt, input.DurationMinutes, student.ExtraTimeMinutes))
            {
                Issue("DURATION_EXCEEDS_SHIFT", "Student", student.StudentId, "Full exam duration plus extra time must fit after entry closes.");
            }
        }
        var rooms = input.Rooms.Select(room => new AvailableRoom(room,
            room.Seats.Where(seat => seat.IsAvailable && seat.HasComputer && (!input.RequiresCameraSeat || seat.HasCamera))
                .OrderBy(seat => seat.RowNumber).ThenBy(seat => seat.ColumnNumber).ThenBy(seat => seat.SeatId).ToList()))
            .OrderByDescending(room => room.Seats.Count).ThenBy(room => room.Room.RoomId).ToList();
        if (rooms.Sum(room => room.Seats.Count) < request.Students.Count)
        {
            Issue("INSUFFICIENT_SEATS", "Room", null, "Selected rooms do not have enough suitable seats.");
        }
        var selected = new List<AvailableRoom>();
        var capacity = 0;
        foreach (var room in rooms.Where(room => room.Seats.Count > 0))
        {
            if (!useAllRooms && capacity >= request.Students.Count)
            {
                break;
            }
            selected.Add(room);
            capacity += room.Seats.Count;
        }
        if (useAllRooms && (selected.Count != input.Rooms.Count || request.Students.Count < selected.Count))
        {
            Issue("EMPTY_ROOM", "Room", null, "Every shared shift room needs suitable seats and at least one student. Configure fewer rooms before allocating.");
        }
        if ((long)selected.Count * request.InvigilatorsPerRoom > input.Lecturers.Count)
        {
            Issue("INSUFFICIENT_INVIGILATORS", "Lecturer", null, "Not enough lecturers for the rooms being used.");
        }
        if (issues.Count != 0)
        {
            return new(request.RequestId, false, null, [], request.RoomIds, request.LecturerIds, issues);
        }

        var students = request.Students.OrderBy(student => Rank(request.RequestId, "student", student.StudentId), StringComparer.Ordinal)
            .ThenBy(student => student.StudentId).ToList();
        var lecturers = input.Lecturers.OrderBy(lecturer => Rank(request.RequestId, "lecturer", lecturer.UserId), StringComparer.Ordinal)
            .ThenBy(lecturer => lecturer.UserId).ToList();
        var studentNames = input.Students.ToDictionary(student => student.UserId, student => student.Name);
        // Distribute round-robin to balance rooms, skipping rooms once their usable seats are filled.
        var allocations = selected.Select(_ => new List<ExamEnrollmentSelection>()).ToList();
        var cursor = 0;
        foreach (var student in students)
        {
            while (allocations[cursor].Count == selected[cursor].Seats.Count)
            {
                cursor = (cursor + 1) % selected.Count;
            }
            allocations[cursor].Add(student);
            cursor = (cursor + 1) % selected.Count;
        }
        var plans = new List<BulkScheduleRoomPlanDto>();
        for (var index = 0; index < selected.Count; index++)
        {
            var room = selected[index];
            var assignedStudents = allocations[index].Select((student, seatIndex) =>
            {
                var seat = room.Seats[seatIndex];
                return new BulkScheduleStudentDto(student.StudentId, studentNames[student.StudentId], seat.SeatId, seat.SeatCode,
                    seat.RowNumber, seat.ColumnNumber, student.ExtraTimeMinutes, student.AccommodationNotes);
            }).ToList();
            var invigilators = lecturers.Skip(index * request.InvigilatorsPerRoom).Take(request.InvigilatorsPerRoom)
                .Select((lecturer, lecturerIndex) => new BulkScheduleInvigilatorDto(lecturer.UserId, lecturer.Name, lecturerIndex == 0)).ToList();
            plans.Add(new(room.Room.RoomId, room.Room.RoomCode, room.Room.RoomName, room.Seats.Count, assignedStudents, invigilators));
        }
        return new(request.RequestId, true, null, plans,
            input.Rooms.Select(room => room.RoomId).Except(plans.Select(room => room.RoomId)).Order().ToList(),
            request.LecturerIds.Except(plans.SelectMany(room => room.Invigilators).Select(lecturer => lecturer.LecturerId)).Order().ToList(), []);
    }

    private static string Rank(Guid seed, string kind, Guid id)
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{seed:N}:{kind}:{id:N}")));
    }
}
