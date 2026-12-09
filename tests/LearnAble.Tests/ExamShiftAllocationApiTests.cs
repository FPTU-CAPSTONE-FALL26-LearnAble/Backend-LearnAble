using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using ClosedXML.Excel;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exams.Import;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Settings;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class ExamShiftAllocationApiTests : IDisposable, IClassFixture<AudioApiFactory>
{
    private readonly AudioApiFactory _factory;
    private readonly WebApplicationFactory<Program> _application;
    private readonly HttpClient _client;
    private readonly RoomOperationClock _clock = new();
    internal sealed record Scenario(ExamScheduleBulkApiTests.Scenario People, Guid ShiftId, ExamShiftAllocationRequest Request);

    public ExamShiftAllocationApiTests(AudioApiFactory factory)
    {
        _factory = factory;
        _application = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(_clock);
        }));
        _client = _application.CreateClient();
    }

    internal async Task<Scenario> Setup(bool reserve = true)
    {
        using var bulk = new ExamScheduleBulkApiTests(_factory);
        var people = await bulk.Setup();
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var exam = await db.ExamSubjects.SingleAsync(item => item.ExamSubjectId == people.Request.ExamSubjectId);
        exam.RequiresSealing = true;
        var shift = new ExamShift
        {
            SharedExamSubjectId = exam.ExamSubjectId,
            ExamRoomId = people.Request.RoomIds[0],
            Name = "Shared allocation",
            StartsAt = people.Request.StartsAt,
            EndsAt = people.Request.EndsAt
        };
        db.Add(shift);
        foreach (var roomId in people.Request.RoomIds)
        {
            db.Add(new ExamSchedule
            {
                ExamShiftId = shift.ExamShiftId,
                ExamSubjectId = exam.ExamSubjectId,
                RoomId = roomId,
                EntryOpensAt = people.Request.EntryOpensAt,
                EntryClosesAt = people.Request.EntryClosesAt
            });
        }
        if (reserve)
        {
            var paper = await db.ExamPapers.SingleAsync(item => item.ExamSubjectId == exam.ExamSubjectId);
            // Allocation consumes only reservation metadata; encrypted content is exercised by SealedExamWorkflowTests.
            var version = new ExamPaperVersion
            {
                ExamPaperId = paper.ExamPaperId,
                UniversityId = people.Examiner.UniversityId!.Value,
                SealedBy = people.Examiner.UserId,
                VersionNumber = 1,
                FormatVersion = 1,
                Status = PaperVersionStatus.Reserved,
                SealedAt = _clock.Now,
                PublishedToPoolAt = _clock.Now,
                WrappedDataKey = [1],
                QuestionCount = 1,
                TotalScore = 10
            };
            db.Add(version);
            db.Add(new ExamShiftPaperSelection
            {
                ExamShiftId = shift.ExamShiftId,
                PaperVersionId = version.PaperVersionId,
                SelectedBy = people.Examiner.UserId,
                OperationId = Guid.NewGuid(),
                SelectedAt = _clock.Now
            });
        }
        await db.SaveChangesAsync();
        return new Scenario(people, shift.ExamShiftId, new ExamShiftAllocationRequest(Guid.NewGuid(), people.Request.Students,
            people.Request.LecturerIds, 1));
    }

    internal Task<HttpResponseMessage> Send(Scenario scenario, string suffix, HttpMethod method, object? body = null,
        string? tag = null, AppUser? actor = null, byte[]? workbook = null)
    {
        actor ??= scenario.People.Examiner;
        var jwt = new JwtService(Options.Create(new JwtSettings
        {
            Secret = AudioApiFactory.Secret,
            Issuer = "AudioTests",
            Audience = "AudioTests",
            AccessTokenExpiryMinutes = 60
        }));
        var request = new HttpRequestMessage(method, $"/api/v1/exam-shifts/{scenario.ShiftId}" + suffix);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jwt.GenerateAccessToken(
            actor.UserId, actor.FullName, actor.Email, actor.Role.ToString(), actor.UniversityId));
        if (tag is not null)
        {
            request.Headers.TryAddWithoutValidation("If-Match", tag);
        }
        if (workbook is not null)
        {
            var form = new MultipartFormDataContent();
            form.Add(new ByteArrayContent(workbook), "file", "invigilators.xlsx");
            request.Content = form;
        }
        else if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }
        return _client.SendAsync(request);
    }

    internal async Task<(JsonElement Plan, string Tag)> Preview(Scenario scenario)
    {
        var response = await Send(scenario, "/allocation/preview", HttpMethod.Post, scenario.Request);
        var plan = await ExamScheduleBulkApiTests.Data(response);
        Assert.True(plan.GetProperty("isValid").GetBoolean(), plan.ToString());
        return (plan, response.Headers.ETag!.ToString());
    }

    internal static JsonObject ApplyBody(Scenario scenario, JsonElement plan)
    {
        var body = JsonSerializer.SerializeToNode(scenario.Request, ExamScheduleBulkApiTests.Json)!.AsObject();
        body["expectedPlanHash"] = plan.GetProperty("planHash").GetString();
        return body;
    }

    [Fact]
    public async Task Preview_Uses_Existing_Rooms_And_Apply_Is_Exact_And_Idempotent()
    {
        var scenario = await Setup();
        var (plan, tag) = await Preview(scenario);
        Assert.Equal(3, plan.GetProperty("rooms").GetArrayLength());
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            Assert.False(await db.ExamEnrollments.AnyAsync(item => item.ExamSchedule.ExamShiftId == scenario.ShiftId));
        }
        var reversed = scenario with
        {
            Request = scenario.Request with
            {
                Students = scenario.Request.Students.AsEnumerable().Reverse().ToList(),
                LecturerIds = scenario.Request.LecturerIds.AsEnumerable().Reverse().ToList()
            }
        };
        var repeated = await Preview(reversed);
        Assert.Equal(plan.GetProperty("planHash").GetString(), repeated.Plan.GetProperty("planHash").GetString());
        var applied = await ExamScheduleBulkApiTests.Data(await Send(scenario, "/allocation", HttpMethod.Post, ApplyBody(scenario, plan), tag));
        var retry = await ExamScheduleBulkApiTests.Data(await Send(reversed, "/allocation", HttpMethod.Post, ApplyBody(reversed, plan), tag));
        Assert.Equal(applied.ToString(), retry.ToString());
        Assert.Equal(plan.GetProperty("rooms").ToString(), applied.GetProperty("rooms").ToString());
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            Assert.Equal(3, await db.ExamSchedules.CountAsync(item => item.ExamShiftId == scenario.ShiftId));
            Assert.Equal(5, await db.ExamEnrollments.CountAsync(item => item.ExamSchedule.ExamShiftId == scenario.ShiftId));
            Assert.Equal(5, await db.StudentExamSheets.CountAsync(item => item.Enrollment.ExamSchedule.ExamShiftId == scenario.ShiftId));
            Assert.Equal(3, await db.InvigilatorAssignments.CountAsync(item => item.ExamSchedule.ExamShiftId == scenario.ShiftId && item.AssignmentRole == InvigilatorRole.Chief));
            Assert.Equal(1, await db.AuditLogs.CountAsync(item => item.EntityId == scenario.Request.RequestId));
        }
        var changed = scenario with { Request = scenario.Request with { InvigilatorsPerRoom = 2 } };
        var reused = await Send(changed, "/allocation", HttpMethod.Post, ApplyBody(changed, plan), tag);
        Assert.Equal(HttpStatusCode.Conflict, reused.StatusCode);
        Assert.Contains("REQUEST_ID_REUSED", await reused.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Apply_Requires_ETag_And_Detects_Resource_Changes_Without_Writes()
    {
        var scenario = await Setup();
        var (plan, tag) = await Preview(scenario);
        Assert.Equal((HttpStatusCode)428, (await Send(scenario, "/allocation", HttpMethod.Post, ApplyBody(scenario, plan))).StatusCode);
        var stale = $"\"{scenario.ShiftId:N}-{uint.MaxValue}\"";
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await Send(scenario, "/allocation", HttpMethod.Post, ApplyBody(scenario, plan), stale)).StatusCode);
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var seat = await db.RoomSeats.FirstAsync(item => scenario.People.Request.RoomIds.Contains(item.ExamRoomId));
            seat.SeatCode = "CHANGED";
            await db.SaveChangesAsync();
        }
        var response = await Send(scenario, "/allocation", HttpMethod.Post, ApplyBody(scenario, plan), tag);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("PLAN_CHANGED", await response.Content.ReadAsStringAsync());
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            Assert.False(await db.ExamEnrollments.AnyAsync(item => item.ExamSchedule.ExamShiftId == scenario.ShiftId));
        }
    }

    [Fact]
    public async Task Preview_Enforces_Reservation_Roles_Tenancy_And_Nonempty_Rooms()
    {
        var unreserved = await Setup(reserve: false);
        var response = await Send(unreserved, "/allocation/preview", HttpMethod.Post, unreserved.Request);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("PAPER_SELECTION_REQUIRED", await response.Content.ReadAsStringAsync());
        var scenario = await Setup();
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(scenario, "/allocation/preview", HttpMethod.Post, scenario.Request, actor: scenario.People.Students[0])).StatusCode);
        var unknown = scenario with { ShiftId = Guid.NewGuid() };
        Assert.Equal(HttpStatusCode.NotFound, (await Send(unknown, "/allocation/preview", HttpMethod.Post, unknown.Request)).StatusCode);
        var foreign = await Setup();
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var university = await db.Universities.FirstAsync(item => item.UniversityId != foreign.People.Examiner.UniversityId);
            var actor = new AppUser
            {
                UniversityId = university.UniversityId,
                Role = UserRole.Examiner,
                Status = UserStatus.Active,
                UserCode = Guid.NewGuid().ToString("N")[..12],
                Email = $"{Guid.NewGuid():N}@example.com"
            };
            db.Add(actor);
            await db.SaveChangesAsync();
            Assert.Equal(HttpStatusCode.NotFound, (await Send(foreign, "/allocation/preview", HttpMethod.Post, foreign.Request, actor: actor)).StatusCode);
        }
        var small = scenario with { Request = scenario.Request with { Students = scenario.Request.Students.Take(1).ToList() } };
        var invalid = await ExamScheduleBulkApiTests.Data(await Send(small, "/allocation/preview", HttpMethod.Post, small.Request));
        Assert.False(invalid.GetProperty("isValid").GetBoolean());
        Assert.Contains("EMPTY_ROOM", invalid.ToString());
        var duplicate = scenario with { Request = scenario.Request with { Students = [scenario.Request.Students[0], scenario.Request.Students[0]] } };
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(duplicate, "/allocation/preview", HttpMethod.Post, duplicate.Request)).StatusCode);
    }

    [Fact]
    public async Task Sealed_Exams_Cannot_Use_Legacy_Bulk_Or_Schedule_Creation()
    {
        var scenario = await Setup();
        using var bulk = new ExamScheduleBulkApiTests(_factory);
        var preview = await ExamScheduleBulkApiTests.Data(await bulk.Send("/preview", scenario.People.Examiner, scenario.People.Request));
        Assert.False(preview.GetProperty("isValid").GetBoolean());
        Assert.Contains("SHARED_SHIFT_REQUIRED", preview.ToString());
        var response = await bulk.Send("", scenario.People.Examiner, ExamScheduleBulkApiTests.Creation(scenario.People.Request, new string('a', 64)));
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using var api = new ExamGradingApiTests(_factory);
        var create = await api.Send(HttpMethod.Post, "/examschedules", scenario.People.Examiner, new
        {
            scenario.People.Request.ExamSubjectId,
            ExamShiftId = scenario.ShiftId,
            scenario.People.Request.EntryOpensAt,
            scenario.People.Request.EntryClosesAt
        });
        Assert.Equal(HttpStatusCode.Conflict, create.StatusCode);
        Assert.Contains("SHARED_SHIFT_REQUIRED", await create.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Candidates_And_Import_Resolve_Existing_Active_Lecturers_Without_Writes()
    {
        var scenario = await Setup();
        var search = Uri.EscapeDataString(scenario.People.Lecturers[0].UserCode);
        var candidates = await ExamScheduleBulkApiTests.Data(await Send(scenario, "/invigilator-candidates?search=" + search, HttpMethod.Get));
        Assert.Equal(1, candidates.GetProperty("totalCount").GetInt32());
        Assert.Equal(scenario.People.Lecturers[0].UserId, candidates.GetProperty("items")[0].GetProperty("lecturerId").GetGuid());
        var template = await Send(scenario, "/invigilator-import/template", HttpMethod.Get);
        Assert.Equal(HttpStatusCode.OK, template.StatusCode);
        using var source = new MemoryStream(await template.Content.ReadAsByteArrayAsync());
        using var workbook = new XLWorkbook(source);
        var sheet = workbook.Worksheet(ExamInvigilatorImportWorkbook.SheetName);
        sheet.Cell(2, 1).Value = scenario.People.Lecturers[0].UserCode.ToLowerInvariant();
        sheet.Cell(3, 1).Value = scenario.People.Lecturers[1].UserCode;
        using var output = new MemoryStream();
        workbook.SaveAs(output);
        var validated = await ExamScheduleBulkApiTests.Data(await Send(scenario, "/invigilator-import/validate", HttpMethod.Post, workbook: output.ToArray()));
        Assert.True(validated.GetProperty("canContinue").GetBoolean());
        Assert.Equal(2, validated.GetProperty("validRows").GetInt32());
        sheet.Cell(3, 1).Value = scenario.People.Lecturers[0].UserCode;
        sheet.Cell(4, 1).Value = scenario.People.Students[0].UserCode;
        sheet.Cell(5, 1).Value = "UNKNOWN-CODE";
        using var badOutput = new MemoryStream();
        workbook.SaveAs(badOutput);
        var invalid = await ExamScheduleBulkApiTests.Data(await Send(scenario, "/invigilator-import/validate", HttpMethod.Post, workbook: badOutput.ToArray()));
        Assert.False(invalid.GetProperty("canContinue").GetBoolean());
        Assert.Contains("DUPLICATE_LECTURER", invalid.ToString());
        Assert.Contains("NOT_LECTURER", invalid.ToString());
        Assert.Contains("LECTURER_NOT_FOUND", invalid.ToString());
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        Assert.False(await db.InvigilatorAssignments.AnyAsync(item => item.ExamSchedule.ExamShiftId == scenario.ShiftId));
    }

    [Fact]
    public async Task Applied_Shift_Can_Publish_All_Rooms_And_Notify_Once()
    {
        var scenario = await Setup();
        var (plan, tag) = await Preview(scenario);
        var allocation = await ExamScheduleBulkApiTests.Data(await Send(scenario, "/allocation", HttpMethod.Post, ApplyBody(scenario, plan), tag));
        var publishedResponse = await Send(scenario, "/publish", HttpMethod.Post, tag: allocation.GetProperty("eTag").GetString());
        var published = await ExamScheduleBulkApiTests.Data(publishedResponse);
        Assert.Equal("Published", published.GetProperty("status").GetString());
        await ExamScheduleBulkApiTests.Data(await Send(scenario, "/publish", HttpMethod.Post, tag: publishedResponse.Headers.ETag!.ToString()));
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions);
        var scheduleIds = await db.ExamSchedules.Where(item => item.ExamShiftId == scenario.ShiftId).Select(item => item.ExamScheduleId).ToListAsync();
        var messages = await db.Notifications.Where(item => item.RelatedEntityId.HasValue && scheduleIds.Contains(item.RelatedEntityId.Value)).ToListAsync();
        Assert.Equal(3, messages.Count);
        Assert.All(messages, message => Assert.Equal("ExamSchedule", message.RelatedEntityType));
        Assert.All(await db.ExamSchedules.Where(item => item.ExamShiftId == scenario.ShiftId).ToListAsync(), schedule => Assert.Equal(ExamScheduleStatus.Published, schedule.Status));
        var retry = await ExamScheduleBulkApiTests.Data(await Send(scenario, "/allocation", HttpMethod.Post, ApplyBody(scenario, plan), tag));
        Assert.Equal(allocation.ToString(), retry.ToString());
    }

    [Fact]
    public async Task Preview_Reports_People_Conflicts_And_Camera_And_Extra_Time_Constraints()
    {
        var original = await Setup();
        var allocated = await Preview(original);
        await ExamScheduleBulkApiTests.Data(await Send(original, "/allocation", HttpMethod.Post, ApplyBody(original, allocated.Plan), allocated.Tag));
        var second = await Setup();
        second = second with { Request = second.Request with { Students = original.Request.Students, LecturerIds = original.Request.LecturerIds } };
        var conflicts = await ExamScheduleBulkApiTests.Data(await Send(second, "/allocation/preview", HttpMethod.Post, second.Request));
        Assert.False(conflicts.GetProperty("isValid").GetBoolean());
        Assert.Contains("STUDENT_OVERLAP", conflicts.ToString());
        Assert.Contains("LECTURER_OVERLAP", conflicts.ToString());
        var scenario = await Setup();
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var exam = await db.ExamSubjects.SingleAsync(item => item.ExamSubjectId == scenario.People.Request.ExamSubjectId);
            exam.CameraRequired = true;
            exam.CameraUnavailablePolicy = CameraUnavailablePolicy.Block;
            foreach (var seat in await db.RoomSeats.Where(item => scenario.People.Request.RoomIds.Contains(item.ExamRoomId)).ToListAsync())
            {
                seat.HasCamera = false;
            }
            await db.SaveChangesAsync();
        }
        var camera = await ExamScheduleBulkApiTests.Data(await Send(scenario, "/allocation/preview", HttpMethod.Post, scenario.Request));
        Assert.Contains("INSUFFICIENT_SEATS", camera.ToString());
        var extraTime = scenario with { Request = scenario.Request with { Students = scenario.Request.Students.Select(student => student with { ExtraTimeMinutes = 1440 }).ToList() } };
        var timing = await ExamScheduleBulkApiTests.Data(await Send(extraTime, "/allocation/preview", HttpMethod.Post, extraTime.Request));
        Assert.Contains("DURATION_EXCEEDS_SHIFT", timing.ToString());
    }

    [Fact]
    public async Task Existing_Manual_Assignments_Are_Preserved_And_Invalid_Inputs_Return_400()
    {
        var scenario = await Setup();
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var schedule = await db.ExamSchedules.FirstAsync(item => item.ExamShiftId == scenario.ShiftId);
            db.Add(new ExamEnrollment { ExamScheduleId = schedule.ExamScheduleId, StudentId = scenario.People.Students[0].UserId });
            await db.SaveChangesAsync();
        }
        var response = await Send(scenario, "/allocation/preview", HttpMethod.Post, scenario.Request);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("ALLOCATION_EXISTS", await response.Content.ReadAsStringAsync());
        var malformed = new { scenario.Request.RequestId, Students = new object?[] { null }, scenario.Request.LecturerIds, scenario.Request.InvigilatorsPerRoom };
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(scenario, "/allocation/preview", HttpMethod.Post, malformed)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(scenario, "/invigilator-candidates?pageSize=1000", HttpMethod.Get)).StatusCode);
        await using var check = new LearnAbleDbContext(_factory.DatabaseOptions);
        Assert.Equal(1, await check.ExamEnrollments.CountAsync(item => item.ExamSchedule.ExamShiftId == scenario.ShiftId));
    }

    [Fact]
    public async Task Linked_Availability_Filters_Candidates_And_Is_Rechecked_Before_Apply()
    {
        var scenario = await Setup();
        Guid slotId;
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var exam = await db.ExamSubjects.SingleAsync(item => item.ExamSubjectId == scenario.People.Request.ExamSubjectId);
            var period = new InvigilationRegistrationPeriod
            {
                UniversityId = scenario.People.Examiner.UniversityId!.Value,
                SemesterId = exam.SemesterId,
                CreatedBy = scenario.People.Examiner.UserId,
                Name = "Shared availability",
                Status = InvigilationPeriodStatus.Closed,
                ExamFromDate = DateOnly.FromDateTime(scenario.People.Request.StartsAt.DateTime),
                ExamToDate = DateOnly.FromDateTime(scenario.People.Request.EndsAt.DateTime),
                RegistrationOpensAt = scenario.People.Request.StartsAt.AddDays(-4),
                RegistrationClosesAt = scenario.People.Request.StartsAt.AddDays(-2)
            };
            var slot = new InvigilationRegistrationSlot
            {
                Period = period,
                PeriodId = period.PeriodId,
                Name = "Morning",
                StartsAt = scenario.People.Request.StartsAt,
                EndsAt = scenario.People.Request.EndsAt
            };
            slotId = slot.SlotId;
            db.AddRange(period, slot);
            await db.SaveChangesAsync();
            foreach (var schedule in await db.ExamSchedules.Where(item => item.ExamShiftId == scenario.ShiftId).ToListAsync())
            {
                schedule.InvigilationSlotId = slotId;
            }
            db.Add(new LecturerInvigilationAvailability { SlotId = slotId, LecturerId = scenario.People.Lecturers[0].UserId });
            await db.SaveChangesAsync();
        }
        var candidates = await ExamScheduleBulkApiTests.Data(await Send(scenario, "/invigilator-candidates", HttpMethod.Get));
        Assert.Equal(1, candidates.GetProperty("totalCount").GetInt32());
        Assert.Equal(scenario.People.Lecturers[0].UserId, candidates.GetProperty("items")[0].GetProperty("lecturerId").GetGuid());
        var invalid = await ExamScheduleBulkApiTests.Data(await Send(scenario, "/allocation/preview", HttpMethod.Post, scenario.Request));
        Assert.Contains("LECTURER_NOT_AVAILABLE", invalid.ToString());
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            foreach (var lecturer in scenario.People.Lecturers.Skip(1))
            {
                db.Add(new LecturerInvigilationAvailability { SlotId = slotId, LecturerId = lecturer.UserId });
            }
            await db.SaveChangesAsync();
        }
        var (plan, tag) = await Preview(scenario);
        await using (var db = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var choice = await db.InvigilationAvailabilities.SingleAsync(item => item.SlotId == slotId && item.LecturerId == scenario.People.Lecturers[1].UserId);
            db.Remove(choice);
            await db.SaveChangesAsync();
        }
        var rejected = await Send(scenario, "/allocation", HttpMethod.Post, ApplyBody(scenario, plan), tag);
        Assert.Equal(HttpStatusCode.Conflict, rejected.StatusCode);
        Assert.Contains("LECTURER_NOT_AVAILABLE", await rejected.Content.ReadAsStringAsync());
        await using var verification = new LearnAbleDbContext(_factory.DatabaseOptions);
        Assert.False(await verification.InvigilatorAssignments.AnyAsync(item => item.ExamSchedule.ExamShiftId == scenario.ShiftId));
    }

    public void Dispose()
    {
        _client.Dispose();
        _application.Dispose();
    }
}
