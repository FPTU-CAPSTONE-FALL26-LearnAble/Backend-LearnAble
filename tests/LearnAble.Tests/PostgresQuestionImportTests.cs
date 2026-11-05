using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using LearnAble.BE.Repositories.Tenancy;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Questions.Import;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class PostgresQuestionImportTests
{
    private sealed record Scope(Guid? UniversityId, bool IsSystemAdministrator = false) : IUniversityContext;

    private static DbContextOptions<LearnAbleDbContext> Options()
    {
        var connection = Environment.GetEnvironmentVariable("LEARNABLE_EXAM_TEST_CONNECTION")!;
        var settings = new NpgsqlConnectionStringBuilder(connection);
        if (settings.Host is not ("127.0.0.1" or "localhost") || settings.Database?.StartsWith("learnable_exam_check_", StringComparison.Ordinal) != true)
        {
            throw new InvalidOperationException("Use a disposable local learnable_exam_check_* database.");
        }
        return new DbContextOptionsBuilder<LearnAbleDbContext>().UseNpgsql(connection).Options;
    }

    [PostgresExamFact]
    public async Task Real_Postgres_Imports_Options_And_Rolls_Back_After_Save_Failure()
    {
        var options = Options();
        await using var setup = new LearnAbleDbContext(options);
        var university = await setup.Universities.FirstAsync();
        var actor = new AppUser
        {
            UniversityId = university.UniversityId, Role = UserRole.Lecturer, Status = UserStatus.Active,
            UserCode = Guid.NewGuid().ToString("N")[..16], Email = $"{Guid.NewGuid():N}@example.com"
        };
        var subject = new Subject { UniversityId = university.UniversityId, SubjectCode = Guid.NewGuid().ToString("N")[..12], SubjectNameEn = "Import transaction test" };
        var topic = new Topic { SubjectId = subject.SubjectId, TopicName = "Transactions" };
        setup.AddRange(actor, subject, topic);
        await setup.SaveChangesAsync();
        await using (var db = new LearnAbleDbContext(options, new Scope(university.UniversityId)))
        {
            var repository = new QuestionImportRepository(db, new GenericRepository<Question>(db));
            var service = new QuestionImportService(repository, new QuestionImportWorkbook());
            var template = await service.GetTemplateAsync(subject.SubjectId, CancellationToken.None);
            var bytes = QuestionImportWorkbookTests.FillExamples(template.Content);
            using var validate = new MemoryStream(bytes);
            var preview = await service.ValidateAsync(subject.SubjectId, template.FileName, validate, CancellationToken.None);
            Assert.True(preview.CanImport);
            using var input = new MemoryStream(bytes);
            var result = await service.ImportAsync(new QuestionImportRequest(subject.SubjectId, actor.UserId, preview.FileSha256, false, null),
                template.FileName, input, CancellationToken.None);
            Assert.Equal(3, result.ImportedQuestions);
            Assert.Equal(8, result.ImportedOptions);
            var ids = result.Items.Select(item => item.QuestionId).ToArray();
            Assert.Equal(8, await setup.QuestionOptions.CountAsync(o => ids.Contains(o.QuestionId)));
            Assert.Equal(3, await setup.Questions.CountAsync(q => ids.Contains(q.QuestionId) && q.Status == QuestionStatus.Draft));
        }
        await using (var db = new LearnAbleDbContext(options, new Scope(university.UniversityId)))
        {
            var inner = new QuestionImportRepository(db, new GenericRepository<Question>(db));
            var failing = new FailAfterSaveRepository(inner);
            var service = new QuestionImportService(failing, new QuestionImportWorkbook());
            var template = await service.GetTemplateAsync(subject.SubjectId, CancellationToken.None);
            var marker = Guid.NewGuid().ToString("N");
            var bytes = QuestionImportWorkbookTests.FillExamples(template.Content, sheet =>
            {
                for (var row = 2; row <= 4; row++)
                {
                    sheet.Cell(row, 3).Value = marker + " " + sheet.Cell(row, 3).GetString();
                }
            });
            using var validate = new MemoryStream(bytes);
            var preview = await service.ValidateAsync(subject.SubjectId, template.FileName, validate, CancellationToken.None);
            using var input = new MemoryStream(bytes);
            await Assert.ThrowsAsync<ServicePersistenceException>(() => service.ImportAsync(new QuestionImportRequest(subject.SubjectId, actor.UserId, preview.FileSha256, false, null),
                template.FileName, input, CancellationToken.None));
            Assert.NotEmpty(failing.QuestionIds);
            Assert.False(await setup.Questions.AnyAsync(q => failing.QuestionIds.Contains(q.QuestionId)));
            Assert.False(await setup.QuestionOptions.AnyAsync(o => failing.QuestionIds.Contains(o.QuestionId)));
        }
        await using (var locker = new LearnAbleDbContext(options, new Scope(university.UniversityId)))
        {
            var repository = new QuestionImportRepository(locker, new GenericRepository<Question>(locker));
            var type = await setup.ExamTypes.FirstAsync(t => t.IsActive);
            await using var transaction = await repository.BeginImportAsync(subject.SubjectId, actor.UserId,
                [topic.TopicId], [type.ExamTypeId], CancellationToken.None);
            await using var updater = new LearnAbleDbContext(options, new Scope(university.UniversityId));
            await updater.Database.OpenConnectionAsync();
            await updater.Database.ExecuteSqlRawAsync("SET lock_timeout = '150ms'");
            var selected = await updater.Topics.SingleAsync(t => t.TopicId == topic.TopicId);
            selected.IsActive = false;
            var error = await Record.ExceptionAsync(async () =>
            {
                await updater.SaveChangesAsync();
            });
            Assert.NotNull(error);
            Assert.Equal("55P03", Assert.IsType<PostgresException>(error.GetBaseException()).SqlState);
            await transaction!.CommitAsync(CancellationToken.None);
            // Once the import lock is released, the normal catalog API can change the row.
            await updater.SaveChangesAsync();
        }
    }

    private sealed class FailAfterSaveRepository(IQuestionImportRepository inner) : IQuestionImportRepository
    {
        public Guid[] QuestionIds { get; private set; } = [];
        public Task<QuestionImportCatalog?> GetCatalogAsync(Guid id, CancellationToken ct) => inner.GetCatalogAsync(id, ct);
        public Task<bool> IsLecturerAsync(Guid id, CancellationToken ct) => inner.IsLecturerAsync(id, ct);
        public Task<IReadOnlySet<QuestionImportCandidate>> FindDuplicatesAsync(IReadOnlyList<QuestionImportCandidate> rows, CancellationToken ct) => inner.FindDuplicatesAsync(rows, ct);
        public Task<IRepositoryTransaction?> BeginImportAsync(Guid subjectId, Guid actorId, Guid[] topics, Guid[] types, CancellationToken ct) => inner.BeginImportAsync(subjectId, actorId, topics, types, ct);
        public async Task SaveBatchAsync(IReadOnlyList<Question> questions, CancellationToken ct)
        {
            await inner.SaveBatchAsync(questions, ct);
            QuestionIds = questions.Select(q => q.QuestionId).ToArray();
            throw new RepositoryException(PersistenceFailure.Storage);
        }
    }
}
