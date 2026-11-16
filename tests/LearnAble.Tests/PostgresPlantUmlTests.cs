using Npgsql;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class PostgresPlantUmlTests
{
    [PostgresExamFact]
    public async Task Migration_Seeds_Five_Fpt_Swr302_Essays_And_Enforces_Format_Constraints()
    {
        var settings = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("LEARNABLE_EXAM_TEST_CONNECTION")!);
        if (settings.Host is not ("127.0.0.1" or "localhost") ||
            settings.Database?.StartsWith("learnable_exam_check_", StringComparison.Ordinal) != true)
        {
            throw new InvalidOperationException("Use a disposable local learnable_exam_check_* database.");
        }
        await using var connection = new NpgsqlConnection(settings.ConnectionString);
        await connection.OpenAsync();
        await using var count = new NpgsqlCommand("""
            SELECT count(*) FROM question q
            JOIN topic t ON t.topic_id = q.topic_id
            JOIN subject s ON s.subject_id = t.subject_id
            JOIN university u ON u.university_id = s.university_id
            WHERE t.topic_id = '53575230-0000-0000-0000-000000000001'
              AND s.subject_code = 'SWR302' AND u.code = 'FPTU'
              AND q.question_type = 'Essay' AND q.answer_format = 'PlantUml' AND q.max_words IS NULL
            """, connection);
        Assert.Equal(5L, await count.ExecuteScalarAsync());
        await using var invalid = new NpgsqlCommand("""
            UPDATE question SET max_words = 100
            WHERE question_id = '56575230-0000-0000-0000-000000000001'
            """, connection);
        var error = await Assert.ThrowsAsync<PostgresException>(() => invalid.ExecuteNonQueryAsync());
        Assert.Equal("ck_question_answer_format", error.ConstraintName);
        invalid.CommandText = """
            UPDATE question SET answer_format = 'Mermaid'
            WHERE question_id = '56575230-0000-0000-0000-000000000001'
            """;
        error = await Assert.ThrowsAsync<PostgresException>(() => invalid.ExecuteNonQueryAsync());
        Assert.Equal("ck_question_answer_format", error.ConstraintName);
    }
}
