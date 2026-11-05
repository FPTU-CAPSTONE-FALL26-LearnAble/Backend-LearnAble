using System.Text.Json;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exams;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class ExamScheduleAllocationPlannerTests
{
    [Theory]
    [InlineData(1, 1)]
    [InlineData(15, 1)]
    [InlineData(16, 2)]
    [InlineData(23, 3)]
    [InlineData(25, 3)]
    public void Allocation_Uses_Minimum_Rooms_And_Assigns_Every_Person_Once(int studentCount, int expectedRooms)
    {
        var start = new DateTimeOffset(2030, 10, 20, 1, 0, 0, TimeSpan.Zero);
        var rooms = new[] { 3, 7, 15 }.Select(capacity => new BulkScheduleRoomInputDto(Guid.NewGuid(), "R", "Room", true,
            Enumerable.Range(1, capacity).Select(index => new BulkScheduleSeatDto(Guid.NewGuid(), $"S{index}", 1, index, true, true, true)).ToList())).ToList();
        var students = Enumerable.Range(0, studentCount).Select(_ => new BulkSchedulePersonDto(Guid.NewGuid(), "Student", true)).ToList();
        var lecturers = Enumerable.Range(0, 8).Select(_ => new BulkSchedulePersonDto(Guid.NewGuid(), "Lecturer", true)).ToList();
        var request = new BulkExamScheduleRequest(Guid.NewGuid(), Guid.NewGuid(), "Batch", start, start.AddHours(2), start, start.AddMinutes(15),
            rooms.Select(room => room.RoomId).ToList(), students.Select(student => new ExamEnrollmentSelection(student.UserId)).ToList(),
            lecturers.Select(lecturer => lecturer.UserId).ToList(), 2);
        var input = new BulkAllocationInputDto("Exam", false, 60, new DateOnly(2030, 10, 1), new DateOnly(2030, 11, 1), true, rooms, students, lecturers, []);
        var planner = new ExamScheduleAllocationPlanner();
        var plan = planner.Build(request, input);
        Assert.True(plan.IsValid);
        Assert.Equal(expectedRooms, plan.Rooms.Count);
        Assert.Equal(studentCount, plan.Rooms.SelectMany(room => room.Students).Select(student => student.StudentId).Distinct().Count());
        Assert.Equal(studentCount, plan.Rooms.SelectMany(room => room.Students).Select(student => student.SeatId).Distinct().Count());
        Assert.Equal(expectedRooms * 2, plan.Rooms.SelectMany(room => room.Invigilators).Select(lecturer => lecturer.LecturerId).Distinct().Count());
        Assert.All(plan.Rooms, room =>
        {
            Assert.InRange(room.Students.Count, 1, room.Capacity);
            Assert.Single(room.Invigilators, lecturer => lecturer.IsChief);
        });
        var replay = planner.Build(request with { Students = request.Students.AsEnumerable().Reverse().ToList(), LecturerIds = request.LecturerIds.AsEnumerable().Reverse().ToList() }, input);
        Assert.Equal(JsonSerializer.Serialize(plan), JsonSerializer.Serialize(replay));
    }

    [Fact]
    public void Boundary_Uses_Vietnam_Local_Dates_And_Requires_Full_Duration_After_Entry_Closes()
    {
        var start = new DateTimeOffset(2030, 10, 19, 18, 0, 0, TimeSpan.Zero); // October 20 in Vietnam.
        var student = new BulkSchedulePersonDto(Guid.NewGuid(), "Student", true);
        var lecturer = new BulkSchedulePersonDto(Guid.NewGuid(), "Lecturer", true);
        var room = new BulkScheduleRoomInputDto(Guid.NewGuid(), "R", "Room", true, [new(Guid.NewGuid(), "S", 1, 1, true, true, false)]);
        var request = new BulkExamScheduleRequest(Guid.NewGuid(), Guid.NewGuid(), "Batch", start, start.AddMinutes(75), start, start.AddMinutes(15),
            [room.RoomId], [new(student.UserId)], [lecturer.UserId], 1);
        var input = new BulkAllocationInputDto("Exam", false, 60, new DateOnly(2030, 10, 20), new DateOnly(2030, 10, 20), false, [room], [student], [lecturer], []);
        var planner = new ExamScheduleAllocationPlanner();
        Assert.True(planner.Build(request, input).IsValid);
        var extra = planner.Build(request with { Students = [new(student.UserId, 1)] }, input);
        Assert.Contains(extra.Issues, issue => issue.Code == "DURATION_EXCEEDS_SHIFT");
        var camera = planner.Build(request, input with { RequiresCameraSeat = true });
        Assert.Contains(camera.Issues, issue => issue.Code == "INSUFFICIENT_SEATS");
    }
}
