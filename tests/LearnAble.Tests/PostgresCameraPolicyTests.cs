using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class PostgresCameraPolicyTests
{
    [PostgresExamFact]
    public async Task CameraPolicyPersistsAsStringAndRejectsStaleEtagOnRealPostgres()
    {
        var connection = Environment.GetEnvironmentVariable("LEARNABLE_EXAM_TEST_CONNECTION")!;
        var settings = new NpgsqlConnectionStringBuilder(connection);
        if (settings.Host is not ("127.0.0.1" or "localhost") || settings.Database?.StartsWith("learnable_exam_check_", StringComparison.Ordinal) != true)
            throw new InvalidOperationException("Use a disposable local learnable_exam_check_* database.");
        var options = new DbContextOptionsBuilder<LearnAbleDbContext>().UseNpgsql(connection).Options;
        using var factory = new AudioApiFactory(options);
        using var client = factory.CreateClient();
        await using var db = new LearnAbleDbContext(options);
        var subject = await db.Subjects.FirstAsync();
        var semester = await db.Semesters.FirstAsync(x => x.UniversityId == subject.UniversityId);
        var user = new AppUser { UniversityId = subject.UniversityId, Role = UserRole.Examiner,
            UserCode = Guid.NewGuid().ToString("N")[..12], Email = $"{Guid.NewGuid():N}@example.com" };
        var type = new ExamType { UniversityId = subject.UniversityId, Code = Guid.NewGuid().ToString("N"), Name = "Camera" };
        db.AddRange(user, type);
        await db.SaveChangesAsync();
        var token = new JwtService(Options.Create(new JwtSettings { Secret = AudioApiFactory.Secret,
            Issuer = "AudioTests", Audience = "AudioTests", AccessTokenExpiryMinutes = 60 }))
            .GenerateAccessToken(user.UserId, user.FullName, user.Email, user.Role.ToString(), user.UniversityId);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var created = await client.PostAsJsonAsync("/api/v1/examsubjects", new
        {
            subjectId = subject.SubjectId, examTypeId = type.ExamTypeId, semesterId = semester.SemesterId,
            name = "Real camera policy", cameraRequired = true, cameraUnavailablePolicy = "AllowWithFlag"
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data").GetProperty("examSubjectId").GetGuid();
        var path = $"/api/v1/examsubjects/{id}/camera-policy";
        var get = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        var oldTag = get.Headers.ETag!.ToString();
        async Task<HttpResponseMessage> UpdateAsync(string tag)
        {
            using var request = new HttpRequestMessage(HttpMethod.Put, path)
            {
                Content = JsonContent.Create(new { cameraRequired = true, cameraUnavailablePolicy = "Allow" })
            };
            request.Headers.TryAddWithoutValidation("If-Match", tag);
            return await client.SendAsync(request);
        }
        var updated = await UpdateAsync(oldTag);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.NotEqual(oldTag, updated.Headers.ETag!.ToString());
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await UpdateAsync(oldTag)).StatusCode);
        var saved = await db.ExamSubjects.AsNoTracking().SingleAsync(x => x.ExamSubjectId == id);
        Assert.Equal(CameraUnavailablePolicy.Allow, saved.CameraUnavailablePolicy);
        Assert.True(saved.CameraRequired);
    }
}
