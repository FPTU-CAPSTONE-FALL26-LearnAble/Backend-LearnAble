using System.Net;
using LearnAble.BE.Repositories;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class PostgresInvigilationAvailabilityTests
{
    [PostgresExamFact]
    public async Task Availability_Rolls_Back_With_Audit_And_Stale_Concurrent_Replacement_Cannot_Overwrite()
    {
        var failure = new PostgresNotificationTests.FailureAfterFlush();
        var options = PostgresNotificationTests.Options(failure);
        using var factory = new AudioApiFactory(options);
        using var api = new InvigilationAvailabilityApiTests(factory);
        var s = await api.Setup();var before = await api.Own(s);await InvigilationAvailabilityApiTests.Data(before);
        var tag = InvigilationAvailabilityApiTests.Tag(before);
        failure.Armed = true;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await api.Select(s, [s.SlotIds[0]], tag: tag)).StatusCode);
        await using (var db = new LearnAbleDbContext(options))
        {
            Assert.False(await db.InvigilationAvailabilities.AnyAsync(choice => choice.Slot.PeriodId == s.PeriodId));
            Assert.False(await db.AuditLogs.AnyAsync(audit => audit.EntityId == s.PeriodId && audit.Action == "SetInvigilationAvailability"));
        }
        var race = await Task.WhenAll(api.Select(s, [s.SlotIds[0]], tag: tag), api.Select(s, [s.SlotIds[1]], tag: tag));
        Assert.Single(race, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Single(race, response => response.StatusCode == HttpStatusCode.PreconditionFailed);
        await using (var db = new LearnAbleDbContext(options))
        {
            Assert.Equal(1, await db.InvigilationAvailabilities.CountAsync(choice => choice.Slot.PeriodId == s.PeriodId));
            Assert.Equal(1, await db.AuditLogs.CountAsync(audit => audit.EntityId == s.PeriodId && audit.Action == "SetInvigilationAvailability"));
        }
        // Real PostgreSQL projections/counts, readonly lecturer view and candidate filtering.
        var list = await InvigilationAvailabilityApiTests.Data(await api.Send(HttpMethod.Get, $"/invigilation-periods?semesterId={s.Request.SemesterId}", s.Exam.Examiner));
        Assert.Equal(1, list.GetProperty("totalCount").GetInt32());
        await api.Open_Register_Preview_Replace_And_Close_Respect_Ownership_And_Independent_ETags();
    }
}
