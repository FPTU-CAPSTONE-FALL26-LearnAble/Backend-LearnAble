using LearnAble.BE.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class PostgresStaffAdminMigrationTests
{
    [PostgresExamFact]
    public async Task Role_Migration_Preserves_Users_And_Composite_References_Through_Rollback()
    {
        var source = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("LEARNABLE_EXAM_TEST_CONNECTION")!);
        if (source.Host is not ("127.0.0.1" or "localhost") || source.Database?.StartsWith("learnable_exam_check_", StringComparison.Ordinal) != true)
        {
            throw new InvalidOperationException("Use a disposable local learnable_exam_check_* database.");
        }
        var name = "learnable_exam_check_roles_" + Guid.NewGuid().ToString("N");
        source.Database = "postgres";
        await using var control = new NpgsqlConnection(source.ConnectionString);
        await control.OpenAsync();
        await using (var create = new NpgsqlCommand($"CREATE DATABASE {name}", control))
        {
            await create.ExecuteNonQueryAsync();
        }
        try
        {
            source.Database = name;
            var options = new DbContextOptionsBuilder<LearnAbleDbContext>().UseNpgsql(source.ConnectionString).Options;
            await using var db = new LearnAbleDbContext(options);
            var migrator = db.GetService<IMigrator>();
            const string previous = "20261102152028_RemoveUnusedErdFields";
            await migrator.MigrateAsync(previous);
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO app_user (user_id,user_code,email,password_hash,full_name,role,university_id,is_super_admin,status)
                SELECT 'fafafafa-0000-0000-0000-000000000001','SYSADMINTEST','system@example.com',password_hash,
                    'System administrator','Admin',university_id,true,'Active'
                FROM app_user WHERE user_id='11111111-0000-0000-0000-000000000001';
                UPDATE question SET created_by='11111111-0000-0000-0000-000000000001',creator_role='Admin'
                    WHERE question_id=(SELECT question_id FROM question LIMIT 1);
                UPDATE learning_material SET uploaded_by='11111111-0000-0000-0000-000000000001',uploader_role='Admin'
                    WHERE material_id=(SELECT material_id FROM learning_material LIMIT 1);
                """);
            var beforeUsers = await Value(db, "SELECT md5(string_agg(user_id::text || email || password_hash || status || university_id::text, ',' ORDER BY user_id)) AS \"Value\" FROM app_user");
            var beforeReferences = await Value(db, "SELECT md5(string_agg(question_id::text || created_by::text, ',' ORDER BY question_id)) AS \"Value\" FROM question");
            var beforeConstraints = await Value(db, "SELECT count(*)::text AS \"Value\" FROM pg_constraint WHERE confrelid='app_user'::regclass AND contype='f' AND array_length(confkey, 1) > 1");
            for (var attempt = 0; attempt < 2; attempt++)
            {
                await migrator.MigrateAsync();
                Assert.Equal("Staff", await Role(db, "11111111-0000-0000-0000-000000000001"));
                Assert.Equal("Admin", await Role(db, "fafafafa-0000-0000-0000-000000000001"));
                Assert.Equal("Staff", await Value(db, "SELECT creator_role AS \"Value\" FROM question WHERE created_by='11111111-0000-0000-0000-000000000001' LIMIT 1"));
                Assert.Equal("Staff", await Value(db, "SELECT uploader_role AS \"Value\" FROM learning_material WHERE uploaded_by='11111111-0000-0000-0000-000000000001' LIMIT 1"));
                Assert.Equal("0", await Value(db, "SELECT count(*)::text AS \"Value\" FROM information_schema.columns WHERE table_name='app_user' AND column_name='is_super_admin'"));
                Assert.Equal(beforeUsers, await Value(db, "SELECT md5(string_agg(user_id::text || email || password_hash || status || university_id::text, ',' ORDER BY user_id)) AS \"Value\" FROM app_user"));
                Assert.Equal(beforeReferences, await Value(db, "SELECT md5(string_agg(question_id::text || created_by::text, ',' ORDER BY question_id)) AS \"Value\" FROM question"));
                Assert.Equal(beforeConstraints, await Value(db, "SELECT count(*)::text AS \"Value\" FROM pg_constraint WHERE confrelid='app_user'::regclass AND contype='f' AND array_length(confkey, 1) > 1"));
                await migrator.MigrateAsync(previous);
                Assert.Equal("Admin", await Role(db, "11111111-0000-0000-0000-000000000001"));
                Assert.Equal("false", await Value(db, "SELECT is_super_admin::text AS \"Value\" FROM app_user WHERE user_id='11111111-0000-0000-0000-000000000001'"));
                Assert.Equal("true", await Value(db, "SELECT is_super_admin::text AS \"Value\" FROM app_user WHERE user_id='fafafafa-0000-0000-0000-000000000001'"));
            }
        }
        finally
        {
            NpgsqlConnection.ClearAllPools();
            await using var drop = new NpgsqlCommand($"DROP DATABASE {name} WITH (FORCE)", control);
            await drop.ExecuteNonQueryAsync();
        }
    }

    private static Task<string> Value(LearnAbleDbContext db, string sql) => db.Database.SqlQueryRaw<string>(sql).SingleAsync();
    private static Task<string> Role(LearnAbleDbContext db, string id) => Value(db, $"SELECT role AS \"Value\" FROM app_user WHERE user_id='{id}'");
}
