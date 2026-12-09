using System.Net;
using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Seed;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class QuestionImageApiTests
{
    internal async Task<(Guid PaperId, Guid ExamId)> PublishedPaper(Scenario scenario)
    {
        await ManualAudio(scenario);
        await Data(await Send(scenario.Owner, HttpMethod.Patch, $"/questions/{scenario.QuestionId}/activate"));
        await using var db = new LearnAbleDbContext(Factory.DatabaseOptions);
        var topic = await db.Topics.SingleAsync(topic => topic.TopicId == scenario.TopicId);
        var semester = await db.Semesters.FirstAsync(semester => semester.UniversityId == scenario.Owner.UniversityId);
        var exam = await Data(await Send(scenario.Owner, HttpMethod.Post, "/examsubjects", new
        {
            subjectId = topic.SubjectId,
            examTypeId = ExamTypeSeedData.DevelopmentFinalId,
            semesterId = semester.SemesterId,
            name = "Image snapshot exam",
            durationMinutes = 60,
            passScore = 0
        }), HttpStatusCode.Created);
        var examId = exam.GetProperty("examSubjectId").GetGuid();
        var storedExam = await db.ExamSubjects.SingleAsync(item => item.ExamSubjectId == examId);
        // Cover the retained legacy pipeline; official versioning is covered by the sealed workflow tests.
        storedExam.RequiresSealing = false;
        await db.SaveChangesAsync();
        var paper = await Send(scenario.Owner, HttpMethod.Post, $"/examsubjects/{examId}/papers", new { paperCode = "IMG", name = "Image paper" });
        var paperId = (await Data(paper, HttpStatusCode.Created)).GetProperty("examPaperId").GetGuid();
        var selected = await Send(scenario.Owner, HttpMethod.Put, $"/exampapers/{paperId}/questions",
            new { questions = new[] { new { questionId = scenario.QuestionId } } }, paper.Headers.ETag!.Tag);
        await Data(selected);
        await Data(await Send(scenario.Owner, HttpMethod.Patch, $"/exampapers/{paperId}/publish", tag: selected.Headers.ETag!.Tag));
        return (paperId, examId);
    }

    [Fact]
    public async Task Published_And_Cloned_Papers_Retain_Independent_Images_After_Source_Deletion()
    {
        var scenario = await Setup();
        var uploaded = await Add(scenario, "The original diagram description");
        var imageId = (await Data(uploaded, HttpStatusCode.Created)).GetProperty("images")[0].GetProperty("imageId").GetGuid();
        var paper = await PublishedPaper(scenario);
        string sourceKey;
        await using (var db = new LearnAbleDbContext(Factory.DatabaseOptions))
        {
            sourceKey = (await db.QuestionImages.SingleAsync(image => image.ImageId == imageId)).ObjectKey;
        }
        var preview = await Data(await Send(scenario.Owner, HttpMethod.Get, $"/exampapers/{paper.PaperId}/preview"));
        var view = preview.GetProperty("questions")[0].GetProperty("images")[0];
        Assert.Equal("The original diagram description", view.GetProperty("description").GetString());
        Assert.DoesNotContain(sourceKey, view.GetProperty("url").GetString(), StringComparison.Ordinal);
        await Data(await Send(scenario.Owner, HttpMethod.Delete, $"/questions/{scenario.QuestionId}/images/{imageId}", tag: uploaded.Headers.ETag!.Tag));
        Assert.False(Factory.Storage.Objects.ContainsKey(sourceKey));
        var after = await Data(await Send(scenario.Owner, HttpMethod.Get, $"/exampapers/{paper.PaperId}/preview"));
        Assert.Equal(view.GetProperty("description").GetString(), after.GetProperty("questions")[0].GetProperty("images")[0].GetProperty("description").GetString());
        var current = await Send(scenario.Owner, HttpMethod.Get, $"/exampapers/{paper.PaperId}");
        await Data(current);
        var cloned = await Send(scenario.Owner, HttpMethod.Post, $"/exampapers/{paper.PaperId}/versions", tag: current.Headers.ETag!.Tag);
        var copy = await Data(cloned, HttpStatusCode.Created);
        var clonedId = copy.GetProperty("examPaperId").GetGuid();
        var newPreview = await Data(await Send(scenario.Owner, HttpMethod.Get, $"/exampapers/{clonedId}/preview"));
        var copiedImage = newPreview.GetProperty("questions")[0].GetProperty("images")[0];
        Assert.NotEqual(view.GetProperty("url").GetString(), copiedImage.GetProperty("url").GetString());
        Assert.Equal("The original diagram description", copiedImage.GetProperty("description").GetString());
    }

    [Fact]
    public async Task Student_And_Grader_Receive_Images_From_The_Attempt_Snapshot()
    {
        var scenario = await Setup();
        var uploaded = await Add(scenario, "Diagram captured for this exam");
        var imageId = (await Data(uploaded, HttpStatusCode.Created)).GetProperty("images")[0].GetProperty("imageId").GetGuid();
        var paper = await PublishedPaper(scenario);
        Guid scheduleId;
        Guid enrollmentId;
        AppUser student;
        AppUser examiner;
        await using (var db = new LearnAbleDbContext(Factory.DatabaseOptions))
        {
            student = (await db.StudentProfiles.Include(profile => profile.AppUser).FirstAsync(profile =>
                profile.AppUser.UniversityId == scenario.Owner.UniversityId && profile.AppUser.Status == UserStatus.Active && profile.EnrollmentStatus == EnrollmentStatus.Studying)).AppUser;
            examiner = new AppUser
            {
                Role = UserRole.Examiner,
                UniversityId = scenario.Owner.UniversityId,
                UserCode = Guid.NewGuid().ToString("N")[..12],
                Email = $"{Guid.NewGuid():N}@example.com"
            };
            var room = new ExamRoom { UniversityId = scenario.Owner.UniversityId!.Value, RoomCode = Guid.NewGuid().ToString("N"), Name = "Image exam room" };
            var now = DateTimeOffset.UtcNow;
            var shift = new ExamShift { ExamRoomId = room.ExamRoomId, StartsAt = now.AddMinutes(-1), EndsAt = now.AddHours(2), Name = "Images" };
            var schedule = new ExamSchedule
            {
                ExamSubjectId = paper.ExamId,
                ExamShiftId = shift.ExamShiftId,
                ExamPaperId = paper.PaperId,
                Status = ExamScheduleStatus.Published,
                EntryOpensAt = shift.StartsAt,
                EntryClosesAt = now.AddMinutes(30)
            };
            var enrollment = new ExamEnrollment { ExamScheduleId = schedule.ExamScheduleId, StudentId = student.UserId };
            var seat = new RoomSeat { ExamRoomId = room.ExamRoomId, SeatCode = "A1", RowNumber = 1, ColumnNumber = 1, HasComputer = true };
            db.AddRange(examiner, room, shift, schedule, enrollment, seat,
                new InvigilatorAssignment { ExamScheduleId = schedule.ExamScheduleId, LecturerId = scenario.Owner.UserId, AssignmentRole = InvigilatorRole.Chief },
                new StudentExamSheet { EnrollmentId = enrollment.EnrollmentId, SeatId = seat.SeatId });
            await db.SaveChangesAsync();
            scheduleId = schedule.ExamScheduleId;
            enrollmentId = enrollment.EnrollmentId;
        }
        await Data(await Send(scenario.Owner, HttpMethod.Put, $"/lecturer/exam-schedules/{scheduleId}/enrollments/{enrollmentId}/check-in"));
        await Data(await Send(scenario.Owner, HttpMethod.Post, $"/lecturer/exam-schedules/{scheduleId}/open", new { examPaperId = paper.PaperId }));
        var started = await Data(await Send(student, HttpMethod.Post, $"/me/exam-schedules/{scheduleId}/attempt"), HttpStatusCode.Created);
        var attemptId = started.GetProperty("attemptId").GetGuid();
        var image = started.GetProperty("questions")[0].GetProperty("images")[0];
        Assert.Equal(imageId, image.GetProperty("imageId").GetGuid());
        Assert.Equal("Diagram captured for this exam", image.GetProperty("description").GetString());
        Assert.DoesNotContain("objectKey", started.GetRawText(), StringComparison.OrdinalIgnoreCase);
        await Data(await Send(scenario.Owner, HttpMethod.Delete, $"/questions/{scenario.QuestionId}/images/{imageId}", tag: uploaded.Headers.ETag!.Tag));
        var recovered = await Data(await Send(student, HttpMethod.Get, $"/exam-attempts/{attemptId}"));
        Assert.Equal("Diagram captured for this exam", recovered.GetProperty("questions")[0].GetProperty("images")[0].GetProperty("description").GetString());
        await Data(await Send(student, HttpMethod.Post, $"/exam-attempts/{attemptId}/submit", new { operationId = Guid.NewGuid(), finalAnswers = Array.Empty<object>() }));
        var scores = await Send(examiner, HttpMethod.Get, $"/examschedules/{scheduleId}/results");
        var graded = await Data(await Send(examiner, HttpMethod.Post, $"/examschedules/{scheduleId}/results/auto-grade", tag: scores.Headers.ETag!.Tag));
        Assert.Equal(1, graded.GetProperty("graded").GetInt32());
        var grading = await Data(await Send(examiner, HttpMethod.Get, $"/exam-attempts/{attemptId}/grading"));
        Assert.Equal("Diagram captured for this exam", grading.GetProperty("questions")[0].GetProperty("images")[0].GetProperty("description").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(student, HttpMethod.Get, $"/questions/{scenario.QuestionId}/images")).StatusCode);
    }
}
