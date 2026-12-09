using LearnAble.BE.Services.Validation;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Xunit;

namespace LearnAble.BE.Tests;
public class ErdAlignmentTests(AudioApiFactory factory) : IClassFixture<AudioApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();
    private async Task<AppUser> User(UserRole role)
    {
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var user = await db.AppUsers.FirstOrDefaultAsync(u => u.Role == role);
        if (user is not null)
        {
            return user;
        }

        user = new AppUser
        {
            Role = role,
            UniversityId = (await db.Universities.FirstAsync()).UniversityId,
            Email = $"{Guid.NewGuid():N}@example.com",
            UserCode = Guid.NewGuid().ToString("N")[..15],
            Status = UserStatus.Active
        };
        db.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    private Task<HttpResponseMessage> Send(
        HttpMethod method,
        string path,
        AppUser user,
        object? body = null
    )
    {
        var token = new JwtService(Options.Create(new JwtSettings { Secret = AudioApiFactory.Secret, Issuer = "AudioTests", Audience = "AudioTests", AccessTokenExpiryMinutes = 60 })).GenerateAccessToken(user.UserId, user.FullName, user.Email, user.Role.ToString(), user.UniversityId);
        var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return _client.SendAsync(request);
    }

    private async Task<AppUser> StudentWithProfile()
    {
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        return (await db.StudentProfiles.Include(p => p.AppUser).FirstAsync()).AppUser;
    }

    [Fact]
    public async Task Both_Profiles_Use_UserId_As_Primary_Key_With_Existing_Role_Foreign_Keys()
    {
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        foreach (var type in new[]
        {
            typeof(StudentProfile),
            typeof(LecturerProfile)
        }

        )
        {
            var entity = db.Model.FindEntityType(type)!;
            Assert.Equal("UserId", Assert.Single(entity.FindPrimaryKey()!.Properties).Name);
            Assert.Contains(entity.GetForeignKeys(), fk => fk.PrincipalEntityType.ClrType == typeof(AppUser));
        }

        var admin = await User(UserRole.Staff);
        var student = await db.StudentProfiles.FirstAsync();
        var lecturer = await db.LecturerProfiles.FirstAsync();
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Get, $"/api/v1/studentprofiles/{student.UserId}", admin)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Get, $"/api/v1/lecturerprofiles/{lecturer.UserId}", admin)).StatusCode);
    }

    [Fact]
    public async Task Student_Preferences_Default_Then_RoundTrip_Without_Changing_Another_Student()
    {
        var user = await StudentWithProfile();
        var before = await Send(HttpMethod.Get, "/api/v1/studentprofiles/me/preferences", user);
        Assert.Equal(HttpStatusCode.OK, before.StatusCode);
        var data = (await before.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
        Assert.Equal(1m, data.GetProperty("speechRate").GetDecimal());
        Assert.Equal(16, data.GetProperty("fontSize").GetInt32());
        Assert.Equal(100, data.GetProperty("zoomPercent").GetInt32());
        Assert.True(data.GetProperty("audioFeedbackEnabled").GetBoolean());
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var other = await db.StudentProfiles.AsNoTracking().FirstAsync(p => p.UserId != user.UserId);
        var response = await Send(HttpMethod.Put, "/api/v1/studentprofiles/me/preferences", user, new { userId = other.UserId, voiceCode = "vi-VN-HoaiMyNeural", speechRate = 1.25m, fontSize = 24, zoomPercent = 150, contrastTheme = "HighContrast", preferredInputMethod = "Voice", audioFeedbackEnabled = false });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var after = await db.StudentProfiles.AsNoTracking().SingleAsync(p => p.UserId == user.UserId);
        Assert.Equal("vi-VN-HoaiMyNeural", after.VoiceCode);
        Assert.Equal(1.25m, after.SpeechRate);
        Assert.Equal((short)24, after.FontSize);
        Assert.Equal((short)150, after.ZoomPercent);
        Assert.Equal(ContrastTheme.HighContrast, after.ContrastTheme);
        Assert.Equal(PreferredInputMethod.Voice, after.PreferredInputMethod);
        Assert.False(after.AudioFeedbackEnabled);
        Assert.Equal(other.FontSize, (await db.StudentProfiles.AsNoTracking().SingleAsync(p => p.UserId == other.UserId)).FontSize);
    }

    [Theory]
    [InlineData(0.49, 16, 100, "Default", "Keyboard")]
    [InlineData(2.01, 16, 100, "Default", "Keyboard")]
    [InlineData(1.005, 16, 100, "Default", "Keyboard")]
    [InlineData(1, 11, 100, "Default", "Keyboard")]
    [InlineData(1, 16, 301, "Default", "Keyboard")]
    [InlineData(1, 16, 100, "invalid", "Keyboard")]
    [InlineData(1, 16, 100, "Default", "invalid")]
    public async Task Invalid_Preferences_Are_Rejected(
        double speechRate,
        int fontSize,
        int zoomPercent,
        string contrastTheme,
        string preferredInputMethod
    )
    {
        var response = await Send(HttpMethod.Put, "/api/v1/studentprofiles/me/preferences", await StudentWithProfile(), new { speechRate, fontSize, zoomPercent, contrastTheme, preferredInputMethod });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Lecturer_Cannot_Use_Student_Self_Preferences_Endpoint()
    {
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Put, "/api/v1/studentprofiles/me/preferences", await User(UserRole.Lecturer), new { fontSize = 18 })).StatusCode);
    }

    [Fact]
    public async Task Essay_Metadata_Is_Saved_And_Student_Cannot_Read_The_Authoring_Bank()
    {
        var lecturer = await User(UserRole.Lecturer);
        var student = await User(UserRole.Student);
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var topic = await db.Topics.FirstAsync();
        var response = await Send(HttpMethod.Post, "/api/v1/questions", lecturer, new { topicId = topic.TopicId, content = "Explain database normalization", questionType = "Essay", difficulty = "Medium", referenceAnswer = "A model answer", gradingCriteria = "Accuracy and examples", maxWords = 500, defaultScore = 5, examTypeId = LearnAble.BE.Repositories.Seed.ExamTypeSeedData.DevelopmentFinalId });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
        Assert.Equal("A model answer", created.GetProperty("referenceAnswer").GetString());
        var id = created.GetProperty("questionId").GetGuid();
        var readerResponse = await Send(HttpMethod.Get, $"/api/v1/questions/{id}", student);
        Assert.Equal(HttpStatusCode.Forbidden, readerResponse.StatusCode);
        var examinerResponse = await Send(HttpMethod.Get, $"/api/v1/questions/{id}", await User(UserRole.Examiner));
        Assert.Equal(HttpStatusCode.NotFound, examinerResponse.StatusCode);
        var updated = await Send(HttpMethod.Put, $"/api/v1/questions/{id}", lecturer, new { content = "Now a single choice", questionType = "Single", difficulty = "Easy", defaultScore = 1, examTypeId = LearnAble.BE.Repositories.Seed.ExamTypeSeedData.DevelopmentFinalId });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var row = await db.Questions.SingleAsync(q => q.QuestionId == id);
        Assert.Null(row.ReferenceAnswer);
        Assert.Null(row.GradingCriteria);
        Assert.Null(row.MaxWords);
    }

    [Theory]
    [InlineData("Single", 500)]
    [InlineData("Multiple", 500)]
    [InlineData("Essay", 0)]
    [InlineData("Essay", -1)]
    public async Task Invalid_Essay_Fields_Return_400(string questionType, int maxWords)
    {
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var topic = await db.Topics.FirstAsync();
        var response = await Send(HttpMethod.Post, "/api/v1/questions", await User(UserRole.Lecturer), new { topicId = topic.TopicId, content = "Invalid essay metadata", questionType, referenceAnswer = "Answer", maxWords, examTypeId = LearnAble.BE.Repositories.Seed.ExamTypeSeedData.DevelopmentFinalId });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Material_Status_And_Error_Are_Exposed_To_Managers_And_Error_Is_Hidden_From_Students()
    {
        var lecturer = await User(UserRole.Lecturer);
        var student = await User(UserRole.Student);
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var topic = await db.Topics.FirstAsync();
        var material = new LearningMaterial
        {
            TopicId = topic.TopicId,
            UniversityId = lecturer.UniversityId!.Value,
            UploadedBy = lecturer.UserId,
            UploaderRole = UserRole.Lecturer,
            Status = MaterialStatus.Published,
            IndexingStatus = IndexingStatus.Failed,
            ProcessingError = "Internal worker error"
        };
        db.Add(material);
        await db.SaveChangesAsync();
        var manager = await Send(HttpMethod.Get, $"/api/v1/learningmaterials/{material.MaterialId}", lecturer);
        var data = (await manager.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
        Assert.Equal("Failed", data.GetProperty("indexingStatus").GetString());
        Assert.Equal("Internal worker error", data.GetProperty("processingError").GetString());
        Assert.False(data.TryGetProperty("isIndexed", out _));
        var reader = await Send(HttpMethod.Get, $"/api/v1/learningmaterials/{material.MaterialId}", student);
        Assert.Equal(JsonValueKind.Null, (await reader.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data").GetProperty("processingError").ValueKind);
        var storage = new FakeMaterialStorage();
        var service = LearningMaterialServiceTests.Service(db, storage);
        await service.ReplaceFileAsync(material.MaterialId, "fresh.docx", new MemoryStream(LearningMaterialServiceTests.Docx(Guid.NewGuid().ToString())));
        Assert.Equal(IndexingStatus.Pending, material.IndexingStatus);
        Assert.Null(material.ProcessingError);
    }

    [Fact]
    public async Task Service_Validation_Also_Rejects_Invalid_Preferences_And_Mismatched_Curriculum()
    {
        Assert.Throws<InvalidRequestException>(() => StudentPreferencesValidation.Validate(new(SpeechRate: 3m)));
        await using var db = new LearnAbleDbContext(factory.DatabaseOptions);
        var user = await db.AppUsers.FirstAsync(u => u.Role == UserRole.Student);
        var otherUser = new AppUser
        {
            UniversityId = user.UniversityId,
            Role = UserRole.Student,
            UserCode = "PREF-NEW",
            Email = "preferences-new@example.com"
        };
        db.Add(otherUser);
        await db.SaveChangesAsync();
        var curriculum = await db.Curriculums.FirstAsync();
        var major = await db.Majors.FirstAsync(m => m.MajorId != curriculum.MajorId);
        var service = new StudentProfileService(new StudentProfileRepository(db), new UserRepository(db), new MajorRepository(db), new CurriculumRepository(db));
        await Assert.ThrowsAsync<InvalidRequestException>(() => service.CreateAsync(new(
            otherUser.UserId,
            major.MajorId,
            curriculum.CurriculumId,
            2026
        )));
    }
}
