using System.Net;
using System.Net.Http.Headers;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Seed;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class QuestionImageApiTests
{
    [Fact]
    public async Task ActivePracticeIsSharedForReadingButOnlyItsOwnerCanChangeResources()
    {
        var official = await Setup();
        AppUser other, foreign;
        await using (var db = new LearnAbleDbContext(Factory.DatabaseOptions))
        {
            AppUser Lecturer(Guid university) => new() { UniversityId = university, Role = UserRole.Lecturer,
                UserCode = Guid.NewGuid().ToString("N")[..16], Email = $"{Guid.NewGuid():N}@example.invalid", FullName = "Practice reader" };
            other = Lecturer(official.Owner.UniversityId!.Value);
            foreign = Lecturer(await db.Universities.Where(x => x.UniversityId != other.UniversityId).Select(x => x.UniversityId).FirstAsync());
            db.AddRange(other, foreign); await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.NotFound, (await Send(other, HttpMethod.Get, $"/questions/{official.QuestionId}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(official.Owner, HttpMethod.Put, $"/questions/{official.QuestionId}", new
        { content = "Changed purpose", examTypeId = ExamTypeSeedData.DevelopmentFinalId, questionType = "Essay", purpose = "Practice" })).StatusCode);
        var officialCopy = await Data(await Send(official.Owner, HttpMethod.Post, $"/questions/{official.QuestionId}/copy", new { targetPurpose = "Practice" }), HttpStatusCode.Created);
        Assert.Equal("Practice", officialCopy.GetProperty("purpose").GetString());
        Assert.Equal("Draft", officialCopy.GetProperty("status").GetString());
        var created = await Data(await Send(official.Owner, HttpMethod.Post, "/questions", new
        {
            topicId = official.TopicId, examTypeId = ExamTypeSeedData.DevelopmentFinalId,
            content = "Shared practice question", questionType = "Single", purpose = "Practice"
        }), HttpStatusCode.Created);
        var id = created.GetProperty("questionId").GetGuid();
        var scenario = new Scenario(official.Owner, id, official.TopicId);
        var first = await Data(await Send(official.Owner, HttpMethod.Post, "/questionoptions", new { questionId = id, content = "Yes", isCorrect = true, displayOrder = 1 }), HttpStatusCode.Created);
        await Data(await Send(official.Owner, HttpMethod.Post, "/questionoptions", new { questionId = id, content = "No", isCorrect = false, displayOrder = 2 }), HttpStatusCode.Created);
        var optionId = first.GetProperty("optionId").GetGuid();
        var image = await Add(scenario);
        await ManualAudio(scenario);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(other, HttpMethod.Get, $"/questions/{id}")).StatusCode);
        await using (var db = new LearnAbleDbContext(Factory.DatabaseOptions))
        {
            var q = await db.Questions.FindAsync(id); q!.Status = QuestionStatus.Active;
            await db.SaveChangesAsync();
        }
        Assert.Equal("Practice", (await Data(await Send(other, HttpMethod.Get, $"/questions/{id}"))).GetProperty("purpose").GetString());
        Assert.Equal(HttpStatusCode.OK, (await Send(other, HttpMethod.Get, $"/questionoptions/{optionId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(other, HttpMethod.Get, $"/questions/{id}/images")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(other, HttpMethod.Get, $"/questions/{id}/audio")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(foreign, HttpMethod.Get, $"/questions/{id}")).StatusCode);
        var uploads = Factory.Storage.Uploads; var deletes = Factory.Storage.Deletes;
        Assert.Equal(HttpStatusCode.NotFound, (await Send(other, HttpMethod.Put, $"/questions/{id}", new
        { content = "Changed", examTypeId = ExamTypeSeedData.DevelopmentFinalId, questionType = "Single", purpose = "Practice" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(other, HttpMethod.Delete, $"/questionoptions/{optionId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(other, HttpMethod.Patch, $"/questions/{id}/activate")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(other, HttpMethod.Post, "/question-audio-generation/retry", new { questionId = id })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Upload(scenario, image.Headers.ETag!.Tag, actor: other)).StatusCode);
        var audioUpload = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/questions/{id}/audio");
        audioUpload.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token(other));
        var form = new MultipartFormDataContent(); form.Add(new ByteArrayContent(AudioApiTests.Mp3()), "file", "question.mp3");
        audioUpload.Content = form;
        Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(audioUpload)).StatusCode);
        Assert.Equal(uploads, Factory.Storage.Uploads); Assert.Equal(deletes, Factory.Storage.Deletes);
        var copied = await Data(await Send(other, HttpMethod.Post, $"/questions/{id}/copy", new { targetPurpose = "Practice" }), HttpStatusCode.Created);
        var copyId = copied.GetProperty("questionId").GetGuid();
        Assert.NotEqual(id, copyId);
        Assert.Equal(other.UserId, copied.GetProperty("createdBy").GetGuid());
        Assert.Equal("Draft", copied.GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await Send(official.Owner, HttpMethod.Get, $"/questions/{copyId}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(other, HttpMethod.Post, $"/questions/{id}/copy", new { targetPurpose = "Official" })).StatusCode);
        await using var verify = new LearnAbleDbContext(Factory.DatabaseOptions);
        var originalImage = await verify.QuestionImages.SingleAsync(x => x.QuestionId == id);
        var copiedImage = await verify.QuestionImages.SingleAsync(x => x.QuestionId == copyId);
        Assert.NotEqual(originalImage.ObjectKey, copiedImage.ObjectKey);
        Assert.Equal(2, await verify.QuestionOptions.CountAsync(x => x.QuestionId == copyId));
        Assert.True(await verify.QuestionAudioGenerations.AnyAsync(x => x.QuestionId == copyId));
        Assert.Equal("Shared practice question", (await verify.Questions.FindAsync(id))!.Content);
    }
}
