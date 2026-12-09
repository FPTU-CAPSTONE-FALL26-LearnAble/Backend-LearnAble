using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class StaffAdminAuthorizationTests
{
    [Fact]
    public async Task ExamTypesArePrivateToEachSchoolAndOnlyStaffCanConfigureThem()
    {
        var staff = await CreateActor(UserRole.Staff);
        Guid schoolB;
        await using (var db = new LearnAbleDbContext(factory.DatabaseOptions))
        {
            schoolB = await db.Universities.Where(x => x.UniversityId != staff.UniversityId).Select(x => x.UniversityId).FirstAsync();
        }
        var otherStaff = await CreateActor(UserRole.Staff, schoolB);
        using var initiallyEmpty = await Send(HttpMethod.Get, "/examtypes", otherStaff);
        Assert.Empty((await initiallyEmpty.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data").EnumerateArray());
        var code = "OWN_" + Guid.NewGuid().ToString("N")[..12];
        var body = new { code, name = "School final" };
        async Task<Guid> Create(AppUser user)
        {
            using var response = await Send(HttpMethod.Post, "/examtypes", user, body);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var data = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
            Assert.Equal(user.UniversityId, data.GetProperty("universityId").GetGuid());
            return data.GetProperty("examTypeId").GetGuid();
        }
        var own = await Create(staff);
        var other = await Create(otherStaff);
        Assert.NotEqual(own, other);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Post, "/examtypes", staff, body)).StatusCode);
        foreach (var method in new[] { HttpMethod.Get, HttpMethod.Put, HttpMethod.Delete })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await Send(method, $"/examtypes/{other}", staff, method == HttpMethod.Put ? body : null)).StatusCode);
        }
        var lecturer = await CreateActor(UserRole.Lecturer, staff.UniversityId);
        await using (var db = new LearnAbleDbContext(factory.DatabaseOptions))
        {
            var topic = await db.Topics.Include(x => x.Subject).FirstAsync(x => x.Subject.UniversityId == staff.UniversityId);
            Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Post, "/questions", lecturer,
                new { topicId = topic.TopicId, examTypeId = other, content = "Must not use another school's exam type" })).StatusCode);
            using var template = await Send(HttpMethod.Get, $"/subjects/{topic.SubjectId}/questions/import/template", lecturer);
            Assert.Equal(HttpStatusCode.OK, template.StatusCode);
            using var stream = new MemoryStream(await template.Content.ReadAsByteArrayAsync());
            using var workbook = new ClosedXML.Excel.XLWorkbook(stream);
            var typeIds = workbook.Worksheet("Lists").Column(4).CellsUsed().Skip(1).Select(x => x.GetString()).ToList();
            Assert.Contains(own.ToString(), typeIds);
            Assert.DoesNotContain(other.ToString(), typeIds);
        }
        foreach (var role in new[] { UserRole.Student, UserRole.Lecturer, UserRole.Examiner, UserRole.Admin })
        {
            var actor = await CreateActor(role, staff.UniversityId);
            Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Post, "/examtypes", actor, body)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Put, $"/examtypes/{own}", actor, body)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Delete, $"/examtypes/{own}", actor)).StatusCode);
        }
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Put, $"/examtypes/{own}", staff, new { code, name = "Inactive final", isActive = false })).StatusCode);
        using var list = await Send(HttpMethod.Get, "/examtypes", staff);
        Assert.DoesNotContain((await list.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data").EnumerateArray(), x =>
            x.GetProperty("examTypeId").GetGuid() == own || x.GetProperty("examTypeId").GetGuid() == other);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Delete, $"/examtypes/{own}", staff)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Get, $"/examtypes/{other}", otherStaff)).StatusCode);
    }

    [Fact]
    public async Task ReferencedSchoolExamTypeCanBeDisabledButNotDeleted()
    {
        var staff = await CreateActor(UserRole.Staff);
        Guid id;
        await using (var db = new LearnAbleDbContext(factory.DatabaseOptions))
        {
            var topic = await db.Topics.FirstAsync(x => x.Subject.UniversityId == staff.UniversityId);
            var type = new ExamType { UniversityId = staff.UniversityId!.Value, Code = Guid.NewGuid().ToString("N"), Name = "Used" };
            db.Add(type);
            db.Add(new Question { TopicId = topic.TopicId, ExamTypeId = type.ExamTypeId, CreatedBy = staff.UserId,
                CreatorRole = UserRole.Staff, Content = "Existing question" });
            await db.SaveChangesAsync(); id = type.ExamTypeId;
        }
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Delete, $"/examtypes/{id}", staff)).StatusCode);
    }
}
