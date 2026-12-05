using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Migrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class PostgresExamTypeMigrationTests
{
    [PostgresExamFact]
    public async Task MigrationScopesCatalogAndRewritesForeignSchoolSnapshotsWithoutPersistentMapping()
    {
        var connectionString = Environment.GetEnvironmentVariable("LEARNABLE_EXAM_TEST_CONNECTION")!;
        var settings = new NpgsqlConnectionStringBuilder(connectionString);
        Assert.True(settings.Host is "localhost" or "127.0.0.1");
        Assert.StartsWith("learnable_exam_check_", settings.Database);
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        // All migration operations resolve exclusively to transaction-local temp tables.
        async Task Execute(string sql)
        {
            await using var command = new NpgsqlCommand(sql, connection, transaction);
            await command.ExecuteNonQueryAsync();
        }
        await Execute("""
            SET LOCAL search_path TO pg_temp;
            CREATE TEMP TABLE university (university_id uuid PRIMARY KEY, code text);
            CREATE TEMP TABLE exam_type (exam_type_id uuid PRIMARY KEY, code text, name text, description text, is_active boolean);
            CREATE UNIQUE INDEX "IX_exam_type_code" ON exam_type (code);
            CREATE TEMP TABLE subject (subject_id uuid PRIMARY KEY, university_id uuid);
            CREATE TEMP TABLE topic (topic_id uuid PRIMARY KEY, subject_id uuid);
            CREATE TEMP TABLE question (question_id uuid PRIMARY KEY, topic_id uuid, exam_type_id uuid);
            CREATE TEMP TABLE exam_subject (exam_subject_id uuid PRIMARY KEY, subject_id uuid, exam_type_id uuid);
            CREATE TEMP TABLE exam_paper (exam_paper_id uuid PRIMARY KEY, exam_subject_id uuid);
            CREATE TEMP TABLE exam_question (exam_paper_id uuid, question_snapshot jsonb);
            CREATE TEMP TABLE exam_attempt (attempt_id uuid PRIMARY KEY, exam_paper_id uuid);
            CREATE TEMP TABLE attempt_question_snapshot (attempt_id uuid, content_snapshot jsonb);
            CREATE TEMP TABLE practice_session (practice_session_id uuid PRIMARY KEY, exam_paper_id uuid, snapshot_json jsonb);
            CREATE TEMP TABLE practice_participant (practice_participant_id uuid PRIMARY KEY, practice_session_id uuid);
            CREATE TEMP TABLE practice_attempt (practice_participant_id uuid, snapshot_json jsonb);
            """);
        var fpt = Guid.NewGuid(); var school = Guid.NewGuid(); var emptySchool = Guid.NewGuid();
        var type = Guid.NewGuid(); var subject = Guid.NewGuid(); var topic = Guid.NewGuid();
        var exam = Guid.NewGuid(); var paper = Guid.NewGuid(); var attempt = Guid.NewGuid();
        var practice = Guid.NewGuid(); var participant = Guid.NewGuid();
        // These interpolations contain test-generated UUIDs only.
        await Execute($$$"""
            INSERT INTO university VALUES ('{{{fpt}}}', 'FPTU'), ('{{{school}}}', 'OTHER'), ('{{{emptySchool}}}', 'EMPTY');
            INSERT INTO exam_type VALUES ('{{{type}}}', 'final', 'Final', null, true);
            INSERT INTO subject VALUES ('{{{subject}}}', '{{{school}}}');
            INSERT INTO topic VALUES ('{{{topic}}}', '{{{subject}}}');
            INSERT INTO question VALUES ('{{{Guid.NewGuid()}}}', '{{{topic}}}', '{{{type}}}');
            INSERT INTO exam_subject VALUES ('{{{exam}}}', '{{{subject}}}', '{{{type}}}');
            INSERT INTO exam_paper VALUES ('{{{paper}}}', '{{{exam}}}');
            INSERT INTO exam_question VALUES ('{{{paper}}}', '{"examTypeId":"{{{type}}}","content":"Keep content"}');
            INSERT INTO exam_attempt VALUES ('{{{attempt}}}', '{{{paper}}}');
            INSERT INTO attempt_question_snapshot VALUES ('{{{attempt}}}', '{"examTypeId":"{{{type}}}"}');
            INSERT INTO practice_session VALUES ('{{{practice}}}', '{{{paper}}}', '[{"snapshot":{"examTypeId":"{{{type}}}"}}]');
            INSERT INTO practice_participant VALUES ('{{{participant}}}', '{{{practice}}}');
            INSERT INTO practice_attempt VALUES ('{{{participant}}}', '[{"snapshot":{"examTypeId":"{{{type}}}"}}]');
            """);
        await using var db = new LearnAbleDbContext(new DbContextOptionsBuilder<LearnAbleDbContext>().UseNpgsql(connectionString).Options);
        var generator = db.GetService<IMigrationsSqlGenerator>();
        foreach (var command in generator.Generate(new ScopeExamTypesToUniversity().UpOperations, db.Model))
        {
            await Execute(command.CommandText);
        }
        await using var check = new NpgsqlCommand($$$"""
            SELECT
                (SELECT university_id = '{{{fpt}}}' FROM exam_type WHERE exam_type_id = '{{{type}}}'),
                (SELECT count(*) = 0 FROM exam_type WHERE university_id = '{{{emptySchool}}}'),
                (SELECT count(*) = 1 FROM exam_type WHERE university_id = '{{{school}}}'),
                (SELECT q.exam_type_id = t.exam_type_id FROM question q JOIN exam_type t ON t.university_id = '{{{school}}}'),
                (SELECT e.exam_type_id = t.exam_type_id FROM exam_subject e JOIN exam_type t ON t.university_id = '{{{school}}}'),
                (SELECT q.question_snapshot->>'examTypeId' = t.exam_type_id::text AND q.question_snapshot->>'content' = 'Keep content'
                    FROM exam_question q JOIN exam_type t ON t.university_id = '{{{school}}}'),
                (SELECT q.content_snapshot->>'examTypeId' = t.exam_type_id::text FROM attempt_question_snapshot q JOIN exam_type t ON t.university_id = '{{{school}}}'),
                (SELECT ps.snapshot_json->0->'snapshot'->>'examTypeId' = t.exam_type_id::text FROM practice_session ps JOIN exam_type t ON t.university_id = '{{{school}}}'),
                (SELECT pa.snapshot_json->0->'snapshot'->>'examTypeId' = t.exam_type_id::text FROM practice_attempt pa JOIN exam_type t ON t.university_id = '{{{school}}}');
            """, connection, transaction);
        await using (var reader = await check.ExecuteReaderAsync())
        {
            Assert.True(await reader.ReadAsync());
            for (var i = 0; i < reader.FieldCount; i++) { Assert.True(reader.GetBoolean(i), $"Migration check {i} failed."); }
        }
        await transaction.RollbackAsync();
    }
}
