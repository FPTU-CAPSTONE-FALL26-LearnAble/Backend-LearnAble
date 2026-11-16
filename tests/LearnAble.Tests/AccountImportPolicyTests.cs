using System.Text.Json;
using ClosedXML.Excel;
using LearnAble.BE.API.Security;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Interfaces;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Npgsql;
using Xunit;
namespace LearnAble.BE.Tests;

public sealed class AccountImportPolicyTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }
    [Fact]
    public void PersistedKeyRingSurvivesProviderRestartAndBindsCiphertextToBatchAndPurpose()
    {
        var directory = Path.Combine(Path.GetTempPath(), "learnable-import-keys-" + Guid.NewGuid().ToString("N"));
        try
        {
            var id = Guid.NewGuid();
            string encrypted;
            using (var first = new ServiceCollection().AddLogging().AddDataProtection().SetApplicationName("ImportKeyTest")
                .PersistKeysToFileSystem(new DirectoryInfo(directory)).Services.BuildServiceProvider())
            {
                encrypted = new AccountImportProtector(first.GetRequiredService<IDataProtectionProvider>()).Protect(id, "rows", "test data");
            }
            using var second = new ServiceCollection().AddLogging().AddDataProtection().SetApplicationName("ImportKeyTest")
                .PersistKeysToFileSystem(new DirectoryInfo(directory)).Services.BuildServiceProvider();
            var protector = new AccountImportProtector(second.GetRequiredService<IDataProtectionProvider>());
            Assert.Equal("test data", protector.Unprotect(id, "rows", encrypted));
            Assert.Throws<System.Security.Cryptography.CryptographicException>(() => protector.Unprotect(Guid.NewGuid(), "rows", encrypted));
            Assert.Throws<System.Security.Cryptography.CryptographicException>(() => protector.Unprotect(id, "credentials", encrypted));
        }
        finally { if (Directory.Exists(directory)) { Directory.Delete(directory, true); } }
    }
    [Fact]
    public Task LeaseRecoveryAndCredentialExpiryWorkInMemory() => RunAsync(null, false);
    [PostgresExamFact]
    public Task LeaseRecoveryAndCredentialExpiryWorkOnPostgres() => RunAsync(Options(), false);
    [PostgresExamFact]
    public Task DatabaseFailureRollsBackWholeBatchAndEmailCaseRaceIsConstrained() => RunAsync(Options(), true);
    private static DbContextOptions<LearnAbleDbContext> Options()
    {
        var value = Environment.GetEnvironmentVariable("LEARNABLE_EXAM_TEST_CONNECTION")!;
        var connection = new NpgsqlConnectionStringBuilder(value);
        Assert.Equal("127.0.0.1", connection.Host);
        Assert.StartsWith("learnable_exam_check_", connection.Database);
        return new DbContextOptionsBuilder<LearnAbleDbContext>().UseNpgsql(value).Options;
    }
    private static async Task RunAsync(DbContextOptions<LearnAbleDbContext>? options, bool failDatabase)
    {
        using var factory = options is null ? new AudioApiFactory() : new AudioApiFactory(options);
        using var application = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            var worker = services.Single(service => service.ServiceType == typeof(IHostedService) && service.ImplementationType == typeof(AccountImportWorker));
            services.Remove(worker);
        }));
        using var client = application.CreateClient();
        AppUser staff;
        await using (var db = new LearnAbleDbContext(factory.DatabaseOptions))
        {
            var university = await db.Universities.FirstAsync();
            staff = new AppUser
            {
                Role = UserRole.Staff,
                UniversityId = university.UniversityId,
                FullName = "Policy Staff",
                UserCode = Guid.NewGuid().ToString("N")[..15],
                Email = $"{Guid.NewGuid():N}@example.invalid"
            };
            db.Add(staff); await db.SaveChangesAsync();
        }
        var actor = new Mock<IUniversityAccessContext>();
        actor.SetupGet(value => value.Role).Returns("Staff"); actor.SetupGet(value => value.UserId).Returns(staff.UserId);
        actor.SetupGet(value => value.UniversityId).Returns(staff.UniversityId); actor.SetupGet(value => value.SecurityVersion).Returns(0);
        var protector = new AccountImportProtector(new EphemeralDataProtectionProvider());
        var clock = new Clock();
        await using var repository = new AccountImportRepository(factory.DatabaseOptions);
        var service = new AccountImportService(repository, actor.Object, protector, clock);
        var file = await service.TemplateAsync("Examiner", default);
        var prefix = "IP" + Guid.NewGuid().ToString("N")[..10];
        using var workbook = new XLWorkbook(new MemoryStream(file.Content));
        for (var i = 0; i < 2; i++)
        {
            workbook.Worksheet("Examiners").Cell(i + 2, 1).SetValue(prefix + (i + 1));
            workbook.Worksheet("Examiners").Cell(i + 2, 2).SetValue("Policy Examiner");
            workbook.Worksheet("Examiners").Cell(i + 2, 3).SetValue($"{prefix}{i + 1}@example.invalid");
        }
        using var input = new MemoryStream(); workbook.SaveAs(input); input.Position = 0;
        var preview = await service.PreviewAsync("Examiner", input, default);
        Assert.Equal("Preview", preview.Status);
        if (!failDatabase)
        {
            // A fresh authenticated session may confirm an earlier preview after a password change.
            await using var update = new LearnAbleDbContext(factory.DatabaseOptions);
            var currentStaff = await update.AppUsers.FindAsync(staff.UserId);
            currentStaff!.SecurityVersion++;
            await update.SaveChangesAsync();
            actor.SetupGet(value => value.SecurityVersion).Returns(currentStaff.SecurityVersion);
        }
        await service.CommitAsync(preview.BatchId, new(Guid.NewGuid(), preview.Revision), default);
        var claimed = await repository.ClaimAsync(clock.Now, default);
        Assert.NotNull(claimed);
        Assert.False(claimed!.EncryptedRows!.Contains(prefix));
        // Simulate a process dying after claim. A new repository/processor must recover the expired lease.
        clock.Now = clock.Now.AddMinutes(11);
        var function = "test_import_" + Guid.NewGuid().ToString("N");
        if (failDatabase)
        {
            await using var setup = new LearnAbleDbContext(factory.DatabaseOptions);
            await setup.Database.ExecuteSqlRawAsync($"CREATE FUNCTION {function}() RETURNS trigger AS $$ BEGIN IF NEW.user_code='{prefix}2' THEN RAISE EXCEPTION 'Test import insert failure' USING ERRCODE='23514'; END IF; RETURN NEW; END; $$ LANGUAGE plpgsql; CREATE TRIGGER {function} BEFORE INSERT ON app_user FOR EACH ROW EXECUTE FUNCTION {function}();");
        }
        try
        {
            await using var recoveredRepository = new AccountImportRepository(factory.DatabaseOptions);
            var processor = new AccountImportProcessor(recoveredRepository, protector, clock, NullLogger<AccountImportProcessor>.Instance);
            Assert.True(await processor.ProcessNextAsync(default));
            await using var verification = new LearnAbleDbContext(factory.DatabaseOptions);
            var saved = await verification.Set<AccountImportBatch>().FindAsync(preview.BatchId);
            if (failDatabase)
            {
                Assert.Equal("Rejected", saved!.Status);
                Assert.False(await verification.AppUsers.AnyAsync(user => user.UserCode.StartsWith(prefix)));
                Assert.Null(saved.CredentialsCiphertext);
                var collision = new AppUser
                {
                    UniversityId = staff.UniversityId,
                    Role = UserRole.Examiner,
                    Email = staff.Email.ToUpperInvariant(),
                    UserCode = Guid.NewGuid().ToString("N")[..15],
                    FullName = "Email race"
                };
                verification.Add(collision);
                var error = await Assert.ThrowsAsync<DbUpdateException>(() => verification.SaveChangesAsync());
                Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(error.InnerException).SqlState);
                return;
            }
            Assert.Equal("Committed", saved!.Status);
            Assert.Equal(2, await verification.AppUsers.CountAsync(user => user.UserCode.StartsWith(prefix)));
            clock.Now = clock.Now.AddHours(2);
            repository.ClearTracking();
            var expired = await Assert.ThrowsAsync<AccountImportException>(() => service.CredentialsAsync(preview.BatchId, default));
            Assert.Equal(AccountImportErrorKind.Expired, expired.Kind);
            await processor.PurgeAsync(default);
            verification.ChangeTracker.Clear(); saved = await verification.Set<AccountImportBatch>().FindAsync(preview.BatchId);
            Assert.Null(saved!.CredentialsCiphertext);
            clock.Now = clock.Now.AddDays(2);
            await processor.PurgeAsync(default);
            verification.ChangeTracker.Clear(); saved = await verification.Set<AccountImportBatch>().FindAsync(preview.BatchId);
            Assert.Null(saved!.EncryptedRows);
            repository.ClearTracking();
            Assert.Equal(AccountImportErrorKind.Expired, (await Assert.ThrowsAsync<AccountImportException>(() => service.GetAsync(preview.BatchId, default))).Kind);
            actor.SetupGet(value => value.Role).Returns("Examiner");
            Assert.Equal(AccountImportErrorKind.Forbidden, (await Assert.ThrowsAsync<AccountImportException>(() => service.TemplateAsync("Student", default))).Kind);
        }
        finally
        {
            if (failDatabase)
            {
                await using var cleanup = new LearnAbleDbContext(factory.DatabaseOptions);
                await cleanup.Database.ExecuteSqlRawAsync($"DROP TRIGGER {function} ON app_user; DROP FUNCTION {function}();");
            }
        }
    }
}
