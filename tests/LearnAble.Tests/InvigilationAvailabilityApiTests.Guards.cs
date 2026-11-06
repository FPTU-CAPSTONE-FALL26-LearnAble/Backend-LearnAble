using System.Net;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Tenancy;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class InvigilationAvailabilityApiTests
{
    private sealed record AvailabilityScope(Guid? UniversityId, Guid? UserId, bool IsSystemAdministrator = false) : IUniversityContext;

    [Fact]
    public async Task One_Lecturer_Cannot_Delete_Another_Choice_Or_Inject_Another_Owner()
    {
        var s = await Setup();await Data(await Select(s, [s.SlotIds[0]], s.Exam.Lecturers[1]));
        var state = await Own(s);await Data(state);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Put, $"/lecturer/invigilation-periods/{s.PeriodId}/availability", s.Exam.Lecturers[0],
            new { slotIds = s.SlotIds, lecturerId = s.Exam.Lecturers[1].UserId }, Tag(state))).StatusCode);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions, new AvailabilityScope(s.Exam.Examiner.UniversityId, s.Exam.Lecturers[0].UserId));
        var choice = await db.InvigilationAvailabilities.SingleAsync(choice => choice.SlotId == s.SlotIds[0] && choice.LecturerId == s.Exam.Lecturers[1].UserId);
        db.InvigilationAvailabilities.Remove(choice);
        await Assert.ThrowsAsync<UniversityAccessException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Invalid_Batch_Leaves_No_Partial_Slots_And_Draft_Is_Hidden_From_Lecturers()
    {
        var s = await Setup(false);var examiner = s.Exam.Examiner;
        var list = await Data(await Send(HttpMethod.Get, $"/lecturer/invigilation-periods?semesterId={s.Request.SemesterId}", s.Exam.Lecturers[0]));
        Assert.Equal(0, list.GetProperty("totalCount").GetInt32());
        var detail = await Send(HttpMethod.Get, $"/invigilation-periods/{s.PeriodId}", examiner);await Data(detail);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Post, $"/invigilation-periods/{s.PeriodId}/slots", examiner,
            new { slots = new[] {
                new { name = "Valid", startsAt = s.Exam.Request.StartsAt.AddDays(1), endsAt = s.Exam.Request.EndsAt.AddDays(1) },
                new { name = "Conflicting", startsAt = s.Exam.Request.StartsAt, endsAt = s.Exam.Request.EndsAt }
            } }, Tag(detail))).StatusCode);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        Assert.Equal(2, await db.InvigilationSlots.CountAsync(slot => slot.PeriodId == s.PeriodId));
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Post, $"/invigilation-periods/{s.PeriodId}/slots", examiner,
            new { slots = new[] { new { name = "Outside dates", startsAt = s.Exam.Request.StartsAt.AddDays(-1), endsAt = s.Exam.Request.EndsAt.AddDays(-1) } } }, Tag(detail))).StatusCode);
    }
}
