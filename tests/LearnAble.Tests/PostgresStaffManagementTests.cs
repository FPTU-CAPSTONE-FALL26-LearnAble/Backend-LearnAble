using System.Net;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using Microsoft.EntityFrameworkCore;
using Xunit;
namespace LearnAble.BE.Tests;

public sealed class PostgresStaffManagementTests
{
    [PostgresExamFact]
    public async Task StaffCreationAndCredentialDeliveryRespectUniversityStatus()
    {
        using var factory = new AudioApiFactory(PostgresNotificationTests.Options());
        using var api = new StaffManagementApiTests(factory);
        await api.AdminCannotCreateStaffForInactiveUniversity();
        await api.StaffCredentialDeliveryChecksUniversityAtSendTime(false);
        await api.StaffCredentialDeliveryChecksUniversityAtSendTime(true);
        await CredentialEmailValidationTests.VerifyValidationAsync(factory.DatabaseOptions, LearnAble.BE.Repositories.Enums.CredentialEmailValidationResult.Valid, UserRole.Admin);
        foreach (var result in Enum.GetValues<LearnAble.BE.Repositories.Enums.CredentialEmailValidationResult>())
        {
            await CredentialEmailValidationTests.VerifyValidationAsync(factory.DatabaseOptions, result);
        }
    }

    [PostgresExamFact]
    public async Task EmailRecoveryIsAtomicWithRealAccountLocksAndForeignKeys()
    {
        using var api = new CredentialEmailTests(PostgresNotificationTests.Options());
        await api.RecoveryEmailsAPermanentEightCharacterPasswordAndRevokesSessionsImmediately();
        await api.DeliveryRetriesSameCredentialAndDeletesEncryptedPayloadAfterSuccess();
    }
    [PostgresExamFact]
    public async Task Account_And_Academic_APIs_Work_With_Real_Foreign_Keys_And_Audits()
    {
        using var factory = new AudioApiFactory(PostgresNotificationTests.Options());
        using var api = new StaffManagementApiTests(factory);
        await api.Reset_Emails_Generated_Password_And_Revokes_Access_And_Refresh_Without_Forced_Change();
        await api.Activate_Is_Idempotent_Reset_Does_Not_Activate_And_Managed_Roles_Are_Scoped();
        await api.Role_Correction_Rejects_Profile_And_Privileged_Roles();
        await api.Policy_Read_Is_Virtual_Write_Is_Scoped_And_Requires_Current_ETag();
        await api.Curriculum_Subjects_Replace_Clear_And_Reject_Non_Draft_And_Foreign_Subjects();
        await api.Academic_Update_Preserves_Preferences_And_Rejects_Mismatched_Major();
        await api.Preference_Changes_Do_Not_Invalidate_Academic_ETag_And_Active_Attempts_Block_Editing();
        await api.Admin_Can_Change_Own_Password_And_Deactivation_Revokes_Managed_Sessions();
    }

    [PostgresExamFact]
    public async Task Role_Correction_Uses_SQL_Without_Deleting_User_And_Revokes_Sessions()
    {
        var options = PostgresNotificationTests.Options();
        using var factory = new AudioApiFactory(options);
        using var api = new StaffManagementApiTests(factory);
        var staff = await api.User(UserRole.Staff);
        var target = await api.User(UserRole.Student, staff.UniversityId);
        var login = await StaffManagementApiTests.Data(await api.Anonymous("/auth/login", new { identifier = target.Email, password = StaffManagementApiTests.Password }));
        var token = login.GetProperty("accessToken").GetString()!;
        var result = await api.Send(HttpMethod.Patch, $"/users/{target.UserId}/role", staff,
            new { role = "Lecturer", reason = "Created incorrectly" }, await api.UserTag(staff, target));
        var data = await StaffManagementApiTests.Data(result);
        Assert.Equal("Lecturer", data.GetProperty("role").GetString());
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Send(HttpMethod.Get, "/auth/me", target, token: token)).StatusCode);
        await using var db = new LearnAbleDbContext(options);
        var stored = await db.AppUsers.SingleAsync(u => u.UserId == target.UserId);
        Assert.Equal(target.CreatedAt.ToUnixTimeMilliseconds(), stored.CreatedAt.ToUnixTimeMilliseconds());
        Assert.Equal(target.PasswordHash, stored.PasswordHash);
        Assert.Equal(UserRole.Lecturer, stored.Role);
        Assert.True(await db.RefreshTokens.AnyAsync(t => t.UserId == target.UserId && t.IsRevoked));
        Assert.True(await db.AuditLogs.AnyAsync(a => a.EntityId == target.UserId && a.Action == "CorrectRole"));
    }

    [PostgresExamFact]
    public async Task Reset_Rolls_Back_Credentials_And_Sessions_When_Audit_Save_Fails()
    {
        var failure = new PostgresNotificationTests.FailureAfterFlush();
        var options = PostgresNotificationTests.Options(failure);
        using var factory = new AudioApiFactory(options);
        using var api = new StaffManagementApiTests(factory);
        var staff = await api.User(UserRole.Staff);
        var target = await api.User(UserRole.Student, staff.UniversityId);
        var login = await StaffManagementApiTests.Data(await api.Anonymous("/auth/login", new { identifier = target.Email, password = StaffManagementApiTests.Password }));
        var tag = await api.UserTag(staff, target);
        failure.Armed = true;
        var failed = await api.Send(HttpMethod.Post, $"/users/{target.UserId}/reset-password", staff,
            new { temporaryPassword = "Temporary-Password-456", reason = "Verified" }, tag);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
        await using var db = new LearnAbleDbContext(options);
        var stored = await db.AppUsers.SingleAsync(u => u.UserId == target.UserId);
        Assert.Equal(target.PasswordHash, stored.PasswordHash);
        Assert.Equal(0, stored.SecurityVersion);
        Assert.False(stored.MustChangePassword);
        Assert.False(await db.AuditLogs.AnyAsync(a => a.EntityId == target.UserId));
        var refresh = login.GetProperty("refreshToken").GetString()!;
        Assert.False((await db.RefreshTokens.SingleAsync(t => t.Token == refresh)).IsRevoked);
    }

    [PostgresExamFact]
    public async Task Reset_And_Refresh_Serialize_And_Concurrent_Resets_Consume_Revision_Once()
    {
        var options = PostgresNotificationTests.Options();
        using var factory = new AudioApiFactory(options);
        using var api = new StaffManagementApiTests(factory);
        var staff = await api.User(UserRole.Staff);
        var target = await api.User(UserRole.Student, staff.UniversityId);
        var login = await StaffManagementApiTests.Data(await api.Anonymous("/auth/login", new { identifier = target.Email, password = StaffManagementApiTests.Password }));
        var tag = await api.UserTag(staff, target);
        var resets = new { temporaryPassword = "Temporary-Password-456", reason = "Verified" };
        var path = $"/users/{target.UserId}/reset-password";
        var reset = api.Send(HttpMethod.Post, path, staff, resets, tag);
        var refresh = api.Anonymous("/auth/refresh-token", new { refreshToken = login.GetProperty("refreshToken").GetString() });
        await Task.WhenAll(reset, refresh);
        Assert.Equal(HttpStatusCode.OK, reset.Result.StatusCode);
        Assert.Contains(refresh.Result.StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Unauthorized });
        if (refresh.Result.StatusCode == HttpStatusCode.OK)
        {
            var rotated = await StaffManagementApiTests.Data(refresh.Result);
            Assert.Equal(HttpStatusCode.Unauthorized, (await api.Send(HttpMethod.Get, "/auth/me", target, token: rotated.GetProperty("accessToken").GetString())).StatusCode);
        }
        await using (var db = new LearnAbleDbContext(options))
            Assert.False(await db.RefreshTokens.AnyAsync(t => t.UserId == target.UserId && !t.IsRevoked));
        var nextTag = StaffManagementApiTests.Tag(reset.Result);
        var writes = await Task.WhenAll(api.Send(HttpMethod.Post, path, staff, resets, nextTag), api.Send(HttpMethod.Post, path, staff, resets, nextTag));
        Assert.Single(writes, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Single(writes, response => response.StatusCode == HttpStatusCode.PreconditionFailed);
    }
}
