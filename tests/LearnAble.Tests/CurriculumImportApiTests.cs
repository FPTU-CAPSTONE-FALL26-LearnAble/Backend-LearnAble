using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class CurriculumImportApiTests
{
    [Fact]
    public async Task StaffImportsBothSheets_AndReadsSemester_WhileOtherRolesAreForbidden()
    {
        using var factory = new AudioApiFactory(); using var client = factory.CreateClient();
        using var helper = new StaffManagementApiTests(factory);
        var staff = await helper.User(UserRole.Staff);
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var department = await db.Departments.FirstAsync(d => d.UniversityId == staff.UniversityId);
        db.Majors.Add(new Major { DepartmentId = department.DepartmentId, MajorCode = "IMPORT-MAJOR", MajorName = "Import" });
        db.Subjects.Add(new Subject { UniversityId = staff.UniversityId!.Value, SubjectCode = "IMPORT-SUB", SubjectNameEn = "Import" });
        await db.SaveChangesAsync();
        async Task<HttpResponseMessage> Upload(string route, AppUser? actor, bool invalid = false)
        {
            using var file = CurriculumImportTests.Workbook(mappingCode: invalid ? "UNKNOWN" : "IMPORT-SE");
            using var body = new MultipartFormDataContent(); body.Add(new ByteArrayContent(file.ToArray()), "file", "curriculum.xlsx");
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/curriculums/import" + route) { Content = body };
            if (actor is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", StaffManagementApiTests.Token(actor));
            return await client.SendAsync(request);
        }
        Assert.Equal(HttpStatusCode.Unauthorized, (await Upload("", null)).StatusCode);
        foreach (var role in new[] { UserRole.Admin, UserRole.Lecturer, UserRole.Examiner, UserRole.Student })
            Assert.Equal(HttpStatusCode.Forbidden, (await Upload("", await helper.User(role))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Upload("/validate", staff)).StatusCode);
        Assert.False(await db.Curriculums.AnyAsync(c => c.CurriculumCode == "IMPORT-SE"));
        Assert.Equal(HttpStatusCode.BadRequest, (await Upload("", staff, true)).StatusCode);
        Assert.False(await db.Curriculums.AnyAsync(c => c.CurriculumCode == "IMPORT-SE"));
        var response = await Upload("", staff);
        Assert.True(response.StatusCode == HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var id = json.RootElement.GetProperty("data").GetProperty("createdCurriculumIds")[0].GetGuid();
        var subjects = await helper.Send(HttpMethod.Get, $"/curriculums/{id}/subjects", staff);
        Assert.Equal(HttpStatusCode.OK, subjects.StatusCode);
        var data = await StaffManagementApiTests.Data(subjects);
        Assert.Equal(2, data.GetProperty("subjects")[0].GetProperty("suggestedSemester").GetInt32());
        Assert.Equal(HttpStatusCode.BadRequest, (await Upload("", staff)).StatusCode);
    }
}
