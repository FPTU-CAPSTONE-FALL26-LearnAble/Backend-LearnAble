using System.Net;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Enums;
using Microsoft.EntityFrameworkCore;
using Xunit;
namespace LearnAble.BE.Tests;
public sealed partial class ExamGradingApiTests
{
    [Fact]
    public async Task Examiner_Can_Select_Only_Active_Lecturer_Profiles_For_Assignment()
    {
        var s = await Setup();
        var path = $"/examschedules/{s.ScheduleId}/grading-candidates?search={s.Lecturer.UserCode}";
        var data = await Data(await Send(HttpMethod.Get, path, s.Examiner));
        Assert.Equal(s.Lecturer.UserId, Assert.Single(data.GetProperty("items").EnumerateArray()).GetProperty("lecturerId").GetGuid());
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, path, s.Student)).StatusCode);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var lecturer = await db.AppUsers.SingleAsync(u => u.UserId == s.Lecturer.UserId);
        lecturer.Status = UserStatus.Inactive;
        await db.SaveChangesAsync();
        Assert.Empty((await Data(await Send(HttpMethod.Get, path, s.Examiner))).GetProperty("items").EnumerateArray());
    }
}
