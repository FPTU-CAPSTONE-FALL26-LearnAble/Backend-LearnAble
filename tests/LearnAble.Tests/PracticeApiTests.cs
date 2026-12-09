using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using LearnAble.BE.Services.Coding;
using LearnAble.BE.Services.DTOs;
using Microsoft.Extensions.Configuration;
using ClosedXML.Excel;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Services.Settings;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Xunit;
namespace LearnAble.BE.Tests;

public sealed partial class PracticeApiTests : IDisposable, IClassFixture<AudioApiFactory>
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = new(2035, 1, 1, 10, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }
    private readonly AudioApiFactory _factory;
    private readonly WebApplicationFactory<Program> _app;
    private readonly HttpClient _client;
    private readonly Clock _clock = new();
    private readonly CodingJudge _judge = new();

    private sealed class CodingJudge : IJudge0Client
    {
        private readonly ConcurrentDictionary<string, Judge0Execution> _executions = new();
        private int _responsesToLose;
        public IEnumerable<Judge0Execution> Executions => _executions.Values;
        public void LoseNextResponse() => Interlocked.Exchange(ref _responsesToLose, 1);

        public Task<IReadOnlyList<Judge0Language>> GetLanguagesAsync(CancellationToken token) =>
            Task.FromResult<IReadOnlyList<Judge0Language>>([new(987, "Python (test)"), new(876, "C++ (GCC 9.2.0)"), new(765, "SQL (SQLite 3.27.2)")]);

        public Task<string> DispatchAsync(Judge0Execution execution, CancellationToken token)
        {
            var id = Guid.NewGuid().ToString("D");
            _executions[id] = execution;
            if (Interlocked.Exchange(ref _responsesToLose, 0) == 1)
            {
                throw new Judge0Exception(Judge0Failure.DispatchUncertain);
            }

            return Task.FromResult(id);
        }

        public Task<Judge0Status> GetStatusAsync(string submissionToken, CancellationToken token) =>
            Task.FromResult(Judge0Status.Executed);

        public Task<Judge0Output> GetOutputAsync(string submissionToken, CancellationToken token)
        {
            var execution = _executions[submissionToken];
            var output = execution.Input;
            if (execution.LanguageId == 765)
            {
                output = execution.SourceCode.Contains("HIDDEN-INPUT-42", StringComparison.Ordinal)
                    ? "HIDDEN-INPUT-42" : "public";
            }

            return Task.FromResult(new Judge0Output(System.Text.Encoding.UTF8.GetBytes(output), null, null));
        }
    }
    public PracticeApiTests(AudioApiFactory factory)
    {
        _factory = factory;
        _app = factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Judge0:Enabled"] = "true",
                    ["Judge0:BaseUrl"] = "https://judge0.test",
                    ["Judge0:AuthToken"] = "test-credential",
                    ["Judge0:PythonLanguageName"] = "Python (test)"
                }));
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(_clock);
                services.RemoveAll<IJudge0Client>();
                services.AddSingleton<IJudge0Client>(_judge);
                foreach (var worker in services.Where(item => item.ImplementationType == typeof(PracticeDeadlineWorker) ||
                    item.ImplementationType == typeof(CodingWorker)).ToList())
                {
                    services.Remove(worker);
                }
            });
        });
        _client = _app.CreateClient();
    }
    private sealed record Scenario(AppUser Lecturer, AppUser Examiner, AppUser OtherLecturer, AppUser Student, AppUser Outsider,
        Guid ExamId, ExamAttemptTestData.Paper Paper);
    private async Task<Scenario> Setup()
    {
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var student = await db.StudentProfiles.Include(x => x.AppUser).FirstAsync(x => x.EnrollmentStatus == EnrollmentStatus.Studying && x.AppUser.Status == UserStatus.Active);
        AppUser User(UserRole role) => new() { Role = role, UniversityId = student.AppUser.UniversityId, Status = UserStatus.Active,
            UserCode = Guid.NewGuid().ToString("N")[..15], Email = $"{Guid.NewGuid():N}@example.com", FullName = "Practice " + role };
        var lecturer = User(UserRole.Lecturer); var examiner = User(UserRole.Examiner); var other = User(UserRole.Lecturer); var outsider = User(UserRole.Student);
        db.Add(new StudentProfile { UserId = outsider.UserId, MajorId = student.MajorId, CurriculumId = student.CurriculumId });
        db.AddRange(lecturer, examiner, other, outsider, new LecturerProfile { UserId = lecturer.UserId }, new LecturerProfile { UserId = other.UserId });
        var subject = await db.Subjects.FirstAsync(x => x.UniversityId == student.AppUser.UniversityId);
        var semester = await db.Semesters.FirstAsync(x => x.UniversityId == subject.UniversityId);
        var type = new ExamType { UniversityId = student.AppUser.UniversityId!.Value, Code = Guid.NewGuid().ToString("N"), Name = "Practice" };
        var exam = new ExamSubject { SubjectId = subject.SubjectId, SemesterId = semester.SemesterId, ExamTypeId = type.ExamTypeId,
            CreatedBy = lecturer.UserId, Purpose = "Practice", RequiresSealing = false, Status = ExamSubjectStatus.Ready, PassScore = 3, Name = "Practice test" };
        db.AddRange(type, exam);
        var paper = ExamAttemptTestData.AddPublishedPaper(db, exam, type, lecturer);
        await db.SaveChangesAsync();
        return new(lecturer, examiner, other, student.AppUser, outsider, exam.ExamSubjectId, paper);
    }
    private Task<HttpResponseMessage> Send(string path, AppUser user, HttpMethod? method = null, object? body = null)
    {
        var token = new JwtService(Options.Create(new JwtSettings { Secret = AudioApiFactory.Secret, Issuer = "AudioTests", Audience = "AudioTests", AccessTokenExpiryMinutes = 60 }))
            .GenerateAccessToken(user.UserId, user.FullName, user.Email, user.Role.ToString(), user.UniversityId);
        var request = new HttpRequestMessage(method ?? HttpMethod.Get, "/api/v1" + path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null) request.Content = body is HttpContent content ? content : JsonContent.Create(body);
        return _client.SendAsync(request);
    }
    private static async Task<JsonElement> Data(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}: {text}");
        return JsonDocument.Parse(text).RootElement.GetProperty("data").Clone();
    }
    private string Lecturer(Guid id) => $"/lecturer/practice-sessions/{id}";
    private string Student(Guid id) => $"/me/practice-sessions/{id}";
    private async Task<JsonElement> Create(Scenario s, int duration = 30) => await Data(await Send("/lecturer/practice-sessions", s.Lecturer, HttpMethod.Post,
        new { examPaperId = s.Paper.PaperId, name = "Class Practice", opensAt = _clock.Now.AddMinutes(5), closesAt = _clock.Now.AddMinutes(60), durationMinutes = duration }));
    private async Task<JsonElement> Populate(Scenario s, JsonElement session)
    {
        var id = session.GetProperty("sessionId").GetGuid();
        return await Data(await Send(Lecturer(id) + "/students", s.Lecturer, HttpMethod.Put,
            new { expectedRevision = session.GetProperty("revision").GetGuid(), students = new[] { new { studentId = s.Student.UserId, extraTimeMinutes = 10 } } }));
    }
    private async Task<JsonElement> Transition(Scenario s, JsonElement session, string action) => await Data(await Send(
        Lecturer(session.GetProperty("sessionId").GetGuid()) + "/transition", s.Lecturer, HttpMethod.Post,
        new { expectedRevision = session.GetProperty("revision").GetGuid(), action }));

    [Theory]
    [InlineData("python3")]
    [InlineData("cpp-gcc-9.2.0")]
    [InlineData("sql-sqlite-3.27.2")]
    public async Task CodingPracticeFreezesTestsSelectsLastSubmitAndBlocksReleaseUntilGraded(string languageCode)
    {
        var scenario = await Setup();
        var hidden = "HIDDEN-INPUT-42";
        var sqlite = languageCode == "sql-sqlite-3.27.2";
        string Source(int value) => languageCode switch
        {
            "cpp-gcc-9.2.0" => $"#include <iostream>\nint main() {{ std::cout << {value}; }}",
            "sql-sqlite-3.27.2" => $"SELECT value FROM sample LIMIT {value};",
            _ => $"print({value})"
        };
        string Input(string value) => sqlite
            ? $"CREATE TABLE sample(value TEXT); INSERT INTO sample VALUES ('{value}');"
            : value;
        var json = new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var row = await db.ExamQuestions.SingleAsync(q => q.ExamQuestionId == scenario.Paper.SingleId);
            var frozen = JsonSerializer.Deserialize<FrozenQuestion>(row.QuestionSnapshot, json)! with
            {
                QuestionType = LearnAble.BE.Services.Enums.QuestionType.Coding,
                Options = [],
                Coding = new("Read a line", "Print a line", "One line", "print(input())", 2, 5, 128000,
                    [new(Input("public"), "public", 1, true), new(Input(hidden), "hidden expected", 3, false)],
                    languageCode == "python3" ? null : new Dictionary<string, string> { [languageCode] = "" })
            };
            row.QuestionSnapshot = JsonSerializer.Serialize(frozen, json);
            await db.SaveChangesAsync();
        }

        var session = await Transition(scenario, await Populate(scenario, await Create(scenario)), "open");
        var sessionId = session.GetProperty("sessionId").GetGuid();
        var attempt = await Data(await Send(Student(sessionId) + "/attempt", scenario.Student, HttpMethod.Post));
        var attemptId = attempt.GetProperty("attemptId").GetGuid();
        var questionId = scenario.Paper.SingleId;
        var path = Student(sessionId) + $"/attempts/{attemptId}/questions/{questionId}/code-submissions";
        Assert.DoesNotContain(hidden, attempt.GetRawText(), StringComparison.Ordinal);
        var coding = attempt.GetProperty("questions")[0].GetProperty("coding");
        Assert.Single(coding.GetProperty("examples").EnumerateArray());
        Assert.Equal(languageCode, coding.GetProperty("languageCode").GetString());
        Assert.True(coding.GetProperty("starterCodes").TryGetProperty(languageCode, out _));
        var publishedLanguages = await Data(await Send("/coding/languages", scenario.Lecturer));
        Assert.Contains(publishedLanguages.EnumerateArray(), item => item.GetString() == languageCode);
        var disallowed = languageCode == "python3" ? "cpp-gcc-9.2.0" : "python3";
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(Student(sessionId) + "/answers", scenario.Student, HttpMethod.Put,
            new { operationId = Guid.NewGuid(), attemptQuestionId = questionId, baseRevision = 0, revision = 1,
                answer = new { kind = "Coding", languageCode = disallowed, sourceCode = "runtime is not allowed" } })).StatusCode);

        async Task Save(long revision, string source) => await Data(await Send(Student(sessionId) + "/answers", scenario.Student,
            HttpMethod.Put, new
            {
                operationId = Guid.NewGuid(),
                attemptQuestionId = questionId,
                baseRevision = revision - 1,
                revision,
                answer = new { kind = "Coding", languageCode, sourceCode = source }
            }));

        await Save(1, Source(1));
        var firstRequest = new { operationId = Guid.NewGuid(), expectedRevision = 1 };
        var first = await Data(await Send(path, scenario.Student, HttpMethod.Post, firstRequest));
        var replay = await Data(await Send(path, scenario.Student, HttpMethod.Post, firstRequest));
        Assert.Equal(first.GetProperty("submissionId").GetGuid(), replay.GetProperty("submissionId").GetGuid());
        await Save(2, Source(2));
        var last = await Data(await Send(path, scenario.Student, HttpMethod.Post,
            new { operationId = Guid.NewGuid(), expectedRevision = 2 }));
        await Save(3, Source(3));
        var jobId = last.GetProperty("submissionId").GetGuid();
        Assert.Equal(HttpStatusCode.NotFound, (await Send($"/me/coding-jobs/{jobId}", scenario.Outsider)).StatusCode);

        await Data(await Send(Student(sessionId) + "/submit", scenario.Student, HttpMethod.Post,
            new { operationId = Guid.NewGuid(), finalAnswers = Array.Empty<object>() }));
        var results = await Data(await Send(Lecturer(sessionId), scenario.Lecturer));
        Assert.Equal("CodingPending", results.GetProperty("students")[0].GetProperty("gradingStatus").GetString());
        _clock.Now = _clock.Now.AddSeconds(1);
        var closed = await Transition(scenario, results.GetProperty("session"), "close");
        Assert.Equal(HttpStatusCode.Conflict, (await Send(Lecturer(sessionId) + "/results/release", scenario.Lecturer,
            HttpMethod.Post, new { expectedRevision = closed.GetProperty("revision").GetGuid() })).StatusCode);

        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var jobs = await db.Set<CodingSubmission>().Where(job => job.PracticeAttemptId == attemptId).ToListAsync();
            Assert.Equal(2, jobs.Count);
            var selected = Assert.Single(jobs.Where(job => job.IsSelected));
            Assert.Equal(jobId, selected.SubmissionId);
            Assert.Equal(Source(2), selected.SourceCode);
            Assert.Equal(languageCode, selected.LanguageCode);
            if (!db.Database.IsNpgsql())
            {
                selected.Status = CodingJobStatus.Completed;
                selected.Score = 0.50m;
                await db.SaveChangesAsync();
            }
        }

        if (_factory.DatabaseOptions.Extensions.Any(extension => extension.Info.IsDatabaseProvider &&
            extension.GetType().Name == "NpgsqlOptionsExtension"))
        {
            await using var workerRepository = new CodingWorkerRepository(_factory.DatabaseOptions);
            await using var competingRepository = new CodingWorkerRepository(_factory.DatabaseOptions);
            var claim = await workerRepository.ClaimAsync(_clock.Now, TimeSpan.FromSeconds(1), CancellationToken.None);
            Assert.Equal(jobId, claim?.SubmissionId);
            Assert.Null(await competingRepository.ClaimAsync(_clock.Now, TimeSpan.FromSeconds(1), CancellationToken.None));
            _clock.Now = _clock.Now.AddSeconds(2);

            _judge.LoseNextResponse();
            using var worker = new CodingWorker(_app.Services.GetRequiredService<IServiceScopeFactory>(),
                NullLogger<CodingWorker>.Instance);
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(40));
            await worker.StartAsync(deadline.Token);
            try
            {
                async Task WaitFor(CodingJobStatus status)
                {
                    while (true)
                    {
                        await Task.Delay(150, deadline.Token);
                        _clock.Now = _clock.Now.AddSeconds(1);
                        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
                        if (await db.Set<CodingSubmission>().AnyAsync(job =>
                            job.SubmissionId == jobId && job.Status == status, deadline.Token))
                        {
                            return;
                        }
                    }
                }

                await WaitFor(CodingJobStatus.InfrastructureFailed);
                Assert.Single(_judge.Executions);
                var retryPath = $"/coding-jobs/{jobId}/retry";
                Assert.Equal(HttpStatusCode.NotFound, (await Send(retryPath, scenario.OtherLecturer, HttpMethod.Post)).StatusCode);
                Assert.Equal(HttpStatusCode.Accepted, (await Send(retryPath, scenario.Lecturer, HttpMethod.Post)).StatusCode);
                await WaitFor(CodingJobStatus.Completed);
            }
            finally
            {
                await worker.StopAsync(CancellationToken.None);
            }

            await using var verified = new LearnAbleDbContext(_factory.DatabaseOptions);
            Assert.Equal(3, await verified.Set<CodingExecution>().CountAsync(execution => execution.SubmissionId == jobId));
            Assert.True(await verified.AuditLogs.AnyAsync(log => log.EntityId == jobId && log.Action == "RetryCodingInfrastructureFailure"));
            var expectedInputs = new[] { hidden, "public", "public" };
            if (sqlite)
            {
                Assert.All(_judge.Executions, execution =>
                {
                    Assert.Equal(765, execution.LanguageId);
                    Assert.Empty(execution.Input);
                });
                Assert.Equal(expectedInputs.Select(value => ".bail on\n" + Input(value) + "\n" + Source(2)),
                    _judge.Executions.Select(execution => execution.SourceCode).OrderBy(source => source, StringComparer.Ordinal));
            }
            else
            {
                Assert.Equal(expectedInputs, _judge.Executions.Select(execution => execution.Input)
                    .OrderBy(input => input, StringComparer.Ordinal).ToArray());
                Assert.All(_judge.Executions, execution =>
                {
                    Assert.Equal(Source(2), execution.SourceCode);
                    Assert.Equal(languageCode == "python3" ? 987 : 876, execution.LanguageId);
                });
            }
        }

        var poll = await Data(await Send($"/me/coding-jobs/{jobId}", scenario.Student));
        Assert.Equal("Submitted", poll.GetProperty("status").GetString());
        Assert.False(poll.TryGetProperty("score", out _));
        var updated = await Data(await Send(Lecturer(sessionId), scenario.Lecturer));
        Assert.Equal(0.50m, updated.GetProperty("students")[0].GetProperty("autoScore").GetDecimal());
    }

    [Fact]
    public async Task Roomless_Practice_Roster_Attempt_Grading_Release_And_English_Excel_Work()
    {
        var s = await Setup();
        var session = await Populate(s, await Create(s));
        var id = session.GetProperty("sessionId").GetGuid();
        Assert.Equal(HttpStatusCode.NotFound, (await Send(Student(id) + "/attempt", s.Outsider, HttpMethod.Post)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(Lecturer(id), s.OtherLecturer)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(Lecturer(id), s.Examiner)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(Student(id) + "/attempt", s.Student, HttpMethod.Post)).StatusCode);
        await Transition(s, session, "open");
        var attempt = await Data(await Send(Student(id) + "/attempt", s.Student, HttpMethod.Post));
        var attemptId = attempt.GetProperty("attemptId").GetGuid();
        Assert.Equal(_clock.Now.AddMinutes(40), attempt.GetProperty("deadlineAt").GetDateTimeOffset());
        Assert.DoesNotContain(ExamAttemptTestData.ReferenceAnswerSecret, attempt.GetRawText());
        Assert.DoesNotContain("isCorrect", attempt.GetRawText());
        Assert.Equal(attemptId, (await Data(await Send(Student(id) + "/attempt", s.Student, HttpMethod.Post))).GetProperty("attemptId").GetGuid());
        var operationId = Guid.NewGuid();
        var answer = new { operationId, attemptQuestionId = s.Paper.SingleId, baseRevision = 0, revision = 1,
            answer = new { kind = "Single", selectedOptionIds = new[] { s.Paper.SingleOptions[0] } } };
        await Data(await Send(Student(id) + "/answers", s.Student, HttpMethod.Put, answer));
        await Data(await Send(Student(id) + "/answers", s.Student, HttpMethod.Put, answer));
        Assert.Equal(HttpStatusCode.Conflict, (await Send(Student(id) + "/answers", s.Student, HttpMethod.Put,
            new { operationId = Guid.NewGuid(), attemptQuestionId = s.Paper.SingleId, baseRevision = 0, revision = 1,
                answer = new { kind = "Single", selectedOptionIds = Array.Empty<Guid>() } })).StatusCode);
        var submitted = await Data(await Send(Student(id) + "/submit", s.Student, HttpMethod.Post,
            new { operationId = Guid.NewGuid(), finalAnswers = new object[] {
                new { operationId = Guid.NewGuid(), attemptQuestionId = s.Paper.EssayId, baseRevision = 0, revision = 1,
                    answer = new { kind = "Essay", text = "  @startuml\r\nactor Student\r\n@enduml  " } }
            } }));
        Assert.Equal("Submitted", submitted.GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.Conflict, (await Send(Student(id) + "/result", s.Student)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(Student(id) + "/answers", s.Student, HttpMethod.Put, answer)).StatusCode);
        var results = await Data(await Send(Lecturer(id) + "/results", s.Lecturer));
        Assert.Equal("NeedsManual", results.GetProperty("students")[0].GetProperty("gradingStatus").GetString());
        var grade = await Data(await Send(Lecturer(id) + $"/attempts/{attemptId}/grading", s.Lecturer));
        await Data(await Send(Lecturer(id) + $"/attempts/{attemptId}/grading/{s.Paper.EssayId}", s.Lecturer, HttpMethod.Put,
            new { expectedRevision = grade.GetProperty("revision").GetGuid(), score = 1.5m, feedback = "Good model" }));
        results = await Data(await Send(Lecturer(id), s.Lecturer));
        Assert.Equal(3.5m, results.GetProperty("students")[0].GetProperty("totalScore").GetDecimal());
        _clock.Now = _clock.Now.AddMinutes(1);
        var closed = await Transition(s, results.GetProperty("session"), "close");
        await Data(await Send(Lecturer(id) + "/results/release", s.Lecturer, HttpMethod.Post,
            new { expectedRevision = closed.GetProperty("revision").GetGuid(), showAnswers = false }));
        var studentResult = await Data(await Send(Student(id) + "/result", s.Student));
        Assert.Equal(3.5m, studentResult.GetProperty("result").GetProperty("totalScore").GetDecimal());
        Assert.DoesNotContain(ExamAttemptTestData.ReferenceAnswerSecret, studentResult.GetRawText());
        using var export = await Send(Lecturer(id) + "/results/export", s.Lecturer);
        Assert.Equal(HttpStatusCode.OK, export.StatusCode);
        using var stream = new MemoryStream(await export.Content.ReadAsByteArrayAsync());
        using var workbook = new XLWorkbook(stream);
        Assert.Equal(new[] { "Overview", "Student Results", "Score Distribution", "Question Statistics" }, workbook.Worksheets.Select(x => x.Name));
        Assert.Equal("Student code", workbook.Worksheet("Student Results").Cell(1, 1).GetString());
        Assert.Equal(s.Student.UserCode, workbook.Worksheet("Student Results").Cell(2, 1).GetString());
        Assert.Equal(3.5, workbook.Worksheet("Student Results").Cell(2, 13).GetDouble());
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        Assert.False(await db.ExamSchedules.AnyAsync(x => x.ExamSubjectId == s.ExamId));
    }

    [Fact]
    public async Task Scheduled_Session_Enforces_Window_Extra_Time_Roster_Immutability_And_Automatic_Deadline()
    {
        var s = await Setup();
        var session = await Transition(s, await Populate(s, await Create(s, 1)), "schedule");
        var id = session.GetProperty("sessionId").GetGuid();
        Assert.Equal(HttpStatusCode.Conflict, (await Send(Student(id) + "/attempt", s.Student, HttpMethod.Post)).StatusCode);
        _clock.Now = _clock.Now.AddMinutes(5);
        var attempt = await Data(await Send(Student(id) + "/attempt", s.Student, HttpMethod.Post));
        Assert.Equal(_clock.Now.AddMinutes(11), attempt.GetProperty("deadlineAt").GetDateTimeOffset());
        var latest = await Data(await Send(Lecturer(id), s.Lecturer));
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(Lecturer(id) + "/students", s.Lecturer, HttpMethod.Put,
            new { expectedRevision = latest.GetProperty("session").GetProperty("revision").GetGuid(), students = Array.Empty<object>() })).StatusCode);
        _clock.Now = _clock.Now.AddMinutes(12);
        await using (var scope = _app.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<LearnAble.BE.Services.Interfaces.IPracticeService>().FinalizeDueAsync(default);
        attempt = await Data(await Send(Student(id) + "/attempt", s.Student));
        Assert.Equal("Submitted", attempt.GetProperty("status").GetString());
        Assert.Equal("Deadline", attempt.GetProperty("submissionReason").GetString());
        Assert.Equal(HttpStatusCode.Conflict, (await Send(Student(id) + "/answers", s.Student, HttpMethod.Put,
            new { operationId = Guid.NewGuid(), attemptQuestionId = s.Paper.SingleId, baseRevision = 0, revision = 1,
                answer = new { kind = "Single", selectedOptionIds = Array.Empty<Guid>() } })).StatusCode);
    }

    [Fact]
    public async Task Lecturer_Creates_Practice_And_Official_While_Examiner_Authoring_Is_Removed()
    {
        var s = await Setup();
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var source = await db.ExamSubjects.FindAsync(s.ExamId);
        object Request(string purpose) => new { source!.SubjectId, source.ExamTypeId, source.SemesterId, name = "Role test", purpose };
        var practice = await Data(await Send("/examsubjects", s.Lecturer, HttpMethod.Post, Request("Practice")));
        Assert.False(practice.GetProperty("requiresSealing").GetBoolean());
        Assert.Equal("Practice", practice.GetProperty("purpose").GetString());
        var official = await Data(await Send("/examsubjects", s.Lecturer, HttpMethod.Post, Request("Official")));
        Assert.True(official.GetProperty("requiresSealing").GetBoolean());
        Assert.Equal(HttpStatusCode.Forbidden, (await Send("/examsubjects", s.Examiner, HttpMethod.Post, Request("Practice"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send($"/examsubjects/{s.ExamId}/papers", s.Examiner, HttpMethod.Post,
            new { paperCode = "X", name = "Forbidden" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send($"/exampapers/{s.Paper.PaperId}/publish", s.Examiner, HttpMethod.Patch)).StatusCode);
    }
    [Fact]
    public async Task Lecturer_Roster_Excel_Validation_Is_Owner_Scoped_And_Read_Only()
    {
        var s = await Setup();
        var bytes = ExamStudentImportWorkbookTests.Fill(new LearnAble.BE.Services.Exams.Import.ExamStudentImportWorkbook().CreateTemplate().Content,
            sheet => { sheet.Cell(2, 1).Value = s.Student.UserCode; sheet.Cell(2, 2).Value = 15; });
        MultipartFormDataContent Upload()
        {
            var form = new MultipartFormDataContent(); form.Add(new ByteArrayContent(bytes), "file", "students.xlsx"); return form;
        }
        var path = $"/examsubjects/{s.ExamId}/student-import/validate";
        var preview = await Data(await Send(path, s.Lecturer, HttpMethod.Post, Upload()));
        Assert.True(preview.GetProperty("canContinue").GetBoolean());
        Assert.Equal(s.Student.UserId, preview.GetProperty("rows")[0].GetProperty("studentId").GetGuid());
        Assert.Equal(HttpStatusCode.NotFound, (await Send(path, s.OtherLecturer, HttpMethod.Post, Upload())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(path, s.Examiner, HttpMethod.Post, Upload())).StatusCode);
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        Assert.False(await db.Set<PracticeSession>().AnyAsync(x => x.ExamPaperId == s.Paper.PaperId));
    }

    [Fact]
    public async Task Stale_Rosters_And_Invalid_Final_Answers_Do_Not_Change_Persisted_State()
    {
        var s = await Setup(); var initial = await Create(s);
        var session = await Populate(s, initial); var id = session.GetProperty("sessionId").GetGuid();
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await Send(Lecturer(id) + "/students", s.Lecturer, HttpMethod.Put,
            new { expectedRevision = initial.GetProperty("revision").GetGuid(), students = new[] { new { studentId = s.Student.UserId } } })).StatusCode);
        await Transition(s, session, "open");
        await Data(await Send(Student(id) + "/attempt", s.Student, HttpMethod.Post));
        var latest = await Data(await Send(Lecturer(id), s.Lecturer));
        Assert.Equal(HttpStatusCode.Conflict, (await Send(Lecturer(id) + "/students", s.Lecturer, HttpMethod.Put,
            new { expectedRevision = latest.GetProperty("session").GetProperty("revision").GetGuid(), students = new[] { new { studentId = s.Outsider.UserId } } })).StatusCode);
        var response = await Send(Student(id) + "/submit", s.Student, HttpMethod.Post, new { operationId = Guid.NewGuid(), finalAnswers = new object[] {
            new { operationId = Guid.NewGuid(), attemptQuestionId = s.Paper.EssayId, baseRevision = 0, revision = 1, answer = new { kind = "Essay", text = "Must roll back" } },
            new { operationId = Guid.NewGuid(), attemptQuestionId = Guid.NewGuid(), baseRevision = 0, revision = 1, answer = new { kind = "Essay", text = "Unknown question" } }
        } });
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var recovered = await Data(await Send(Student(id) + "/attempt", s.Student));
        Assert.Equal("Active", recovered.GetProperty("status").GetString());
        Assert.Empty(recovered.GetProperty("answers").EnumerateArray());
    }

    [Fact]
    public async Task Excel_Includes_Assigned_Students_Who_Have_Not_Started_Without_Zero_Grades()
    {
        var s = await Setup(); var session = await Populate(s, await Create(s));
        var id = session.GetProperty("sessionId").GetGuid();
        using var export = await Send(Lecturer(id) + "/results/export", s.Lecturer);
        Assert.Equal(HttpStatusCode.OK, export.StatusCode);
        using var stream = new MemoryStream(await export.Content.ReadAsByteArrayAsync());
        using var workbook = new XLWorkbook(stream);
        var sheet = workbook.Worksheet("Student Results");
        Assert.Equal(s.Student.UserCode, sheet.Cell(2, 1).GetString());
        Assert.Equal("NotStarted", sheet.Cell(2, 5).GetString());
        Assert.True(sheet.Cell(2, 13).IsEmpty());
        Assert.Equal("NotDetermined", sheet.Cell(2, 16).GetString());
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(Lecturer(id) + "/results/export", s.Student)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(Lecturer(id) + "/results/export", s.OtherLecturer)).StatusCode);
    }

    public async Task VerifyConcurrentStartsCreateOnlyOneAttempt()
    {
        var s = await Setup(); var session = await Populate(s, await Create(s));
        var id = session.GetProperty("sessionId").GetGuid();
        await Transition(s, session, "open");
        var responses = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Send(Student(id) + "/attempt", s.Student, HttpMethod.Post)));
        var attempts = new List<Guid>();
        foreach (var response in responses) attempts.Add((await Data(response)).GetProperty("attemptId").GetGuid());
        Assert.Single(attempts.Distinct());
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        Assert.Equal(1, await db.Set<PracticeAttempt>().CountAsync(x => x.Participant.PracticeSessionId == id));
    }

    public void Dispose() { _client.Dispose(); _app.Dispose(); }
}
